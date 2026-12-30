using System.Net;
using System.Net.Http.Headers;
using System.Net.ServerSentEvents;
using System.Text.Json;
using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Infrastructure.Chat;

namespace CvCare.Infrastructure.SignIn;

/// <summary>Use the account's renewable grant OR the selected API key. Never retry under another billing method.</summary>
internal sealed class ResponsesResearch(HttpClient http, Provider provider, Func<CancellationToken, Task<string?>> access)
    : IWebResearch
{
    public async Task<DiscoveryResult> SearchAsync(Connection connection, string request, CancellationToken cancellation)
    {
        if (connection.Provider != provider || provider is not (Provider.ChatGPT or Provider.OpenAI)
            || !connection.Valid || string.IsNullOrWhiteSpace(request) || request.Length > 4000)
        {
            return new AiFailure(AiFailureReason.InvalidRequest, "Check the selected model and search length.");
        }

        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        CancellationToken token = deadline.Token;
        try
        {
            string? bearer = await access(token);
            if (string.IsNullOrEmpty(bearer) || bearer.Any(c => c is < '!' or > '~'))
            {
                return Failure(HttpStatusCode.Unauthorized, null);
            }

            bool plan = provider == Provider.ChatGPT;
            WebRequest body = new(connection.Model, IWebResearch.Instructions,
                [new Input("user", new MessageContent(request, null, true))], false, true, [new("web_search")],
                plan ? null : 3, plan ? null : ["web_search_call.action.sources"]);
            using HttpRequestMessage message = new(HttpMethod.Post, ChatAccount.Resource + "/responses");
            message.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(body, WebJson.Default.WebRequest));
            message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            using HttpResponseMessage response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, token);
            await using Stream stream = await response.Content.ReadAsStreamAsync(token);
            using ResponseStream limited = new(stream);
            if (!response.IsSuccessStatusCode)
            {
                try
                {
                    var error = await JsonSerializer.DeserializeAsync(limited, WebJson.Default.WebEvent, token);
                    return Failure(response.StatusCode, error?.Error?.Code);
                }
                catch (JsonException)
                {
                    return Failure(response.StatusCode, null);
                }
            }

            var events = SseParser.Create(limited, static (_, data) =>
                JsonSerializer.Deserialize(data, WebJson.Default.WebEvent));
            List<WebItem> finished = [];
            await foreach (var item in events.EnumerateAsync(token))
            {
                if (item.Data is not { } part)
                {
                    continue;
                }

                switch (part.Type)
                {
                    case "response.output_item.done" when part.Item is { Type: "web_search_call" or "message" } output:
                        if (finished.Count < 64)
                        {
                            finished.Add(output);
                        }
                        break;
                    case "response.completed" when part.Response is { Status: "completed" } reply:
                        return reply.Output is { Length: > 0 } ? reply.Read() : (reply with { Output = [.. finished] }).Read();
                    case "response.failed" or "error":
                        return Failure(null, part.Response?.Error?.Code ?? part.Error?.Code ?? part.Code);
                    case "response.incomplete" or "response.refusal.delta":
                        return new AiFailure(AiFailureReason.UnusableAnswer, "Search stopped before results were complete.");
                }
            }
        }
        catch (Exception e) when (e is HttpRequestException or IOException or JsonException or StorageException or FormatException
            || (e is OperationCanceledException && !cancellation.IsCancellationRequested))
        {
            // Neither raw server errors nor credentials belong in the UI.
        }

        return new AiFailure(AiFailureReason.Unreachable, "The search connection ended early. Check your connection.");
    }

    private AiFailure Failure(HttpStatusCode? status, string? code) => (status, code) switch
    {
        (_, "insufficient_quota") => new(AiFailureReason.OutOfCredit, "Check the OpenAI API account’s billing and usage limits."),
        (_, "subscription_sharing_usage_limit_exceeded") => new(AiFailureReason.OutOfCredit,
            "Check ChatGPT Settings → Usage. The plan or this app has reached a limit."),
        (_, "subscription_sharing_usage_unavailable") => new(AiFailureReason.Busy,
            "ChatGPT couldn’t check usage. Try again later."),
        (HttpStatusCode.Unauthorized, _) or (_, "subscription_sharing_invalid_user") => new(AiFailureReason.MissingKey,
            provider == Provider.ChatGPT ? "Sign in to ChatGPT in Settings and allow plan usage."
                : "Check the OpenAI API key in Settings."),
        (HttpStatusCode.Forbidden, _) or (_, "subscription_sharing_user_not_eligible") => new(AiFailureReason.Refused,
            "This account or workspace does not allow this request. Check plan permissions."),
        (HttpStatusCode.TooManyRequests, _) => new(AiFailureReason.Busy, "Check usage limits and try again later."),
        (HttpStatusCode.BadRequest, _) or (_, "subscription_sharing_unsupported_capability") => new(AiFailureReason.InvalidRequest,
            "Web search was rejected. Check that your account and selected model support web search."),
        _ => new(AiFailureReason.Unreachable, "The provider couldn’t finish the web search."),
    };
}
