using System.Net.Http.Headers;
using System.Text.Json;
using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Anthropic;

public sealed class ClaudeResearch(HttpClient http, IProviders providers, AnthropicOptions options) : IWebResearch
{

    public async Task<DiscoveryResult> SearchAsync(Connection connection, string request, CancellationToken cancellation)
    {
        if (connection.Provider != Provider.Claude || !connection.Valid || !Connection.AllowedEndpoint(options.BaseUrl)
            || string.IsNullOrWhiteSpace(request) || request.Length > 4000)
        {
            return new AiFailure(AiFailureReason.InvalidRequest, "Check your Claude settings and shorten your search.");
        }

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        try
        {
            string? key = providers.Keys(connection).Read();
            if (string.IsNullOrEmpty(key) || key.Any(c => c is < '!' or > '~'))
            {
                return Failures.NoKey();
            }

            SearchRequest body = new(connection.Model, 3000, IWebResearch.Instructions, [new("user", request)],
                [new("web_search_20250305", "web_search", 3)]);
            using HttpRequestMessage message = new(HttpMethod.Post, new Uri(options.BaseUrl!, "v1/messages"));
            message.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(body, ResearchJson.Default.SearchRequest));
            message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            message.Headers.Add("x-api-key", key);
            message.Headers.Add("anthropic-version", "2023-06-01");
            using HttpResponseMessage response = await http.SendAsync(message, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                return Failures.FromResponse(response);
            }

            byte[] bytes = await response.Content.ReadAsByteArrayAsync(timeout.Token);
            return JsonSerializer.Deserialize(bytes, ResearchJson.Default.ResearchReply)?.Read()
                ?? new AiFailure(AiFailureReason.InvalidRequest, "No search response was received.");
        }
        catch (StorageException error)
        {
            return new AiFailure(AiFailureReason.MissingKey, error.Message);
        }
        catch (Exception error) when (error is HttpRequestException or IOException or JsonException
            || (error is OperationCanceledException && !cancellation.IsCancellationRequested))
        {
            return Failures.ConnectionLost();
        }
    }
}
