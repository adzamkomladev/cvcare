using System.Net;
using System.Net.Http.Headers;
using System.Net.ServerSentEvents;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using CvCare.Application.Ai;
using CvCare.Application.Ports;
using CvCare.Infrastructure.Chat;

namespace CvCare.Infrastructure.SignIn;

public sealed class ResponsesModel(HttpClient http, Func<CancellationToken, Task<string?>> access, string model)
    : ILanguageModel
{
    public async Task<ModelReply> AskAsync(ModelRequest request, CancellationToken cancellation)
    {
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        CancellationToken token = deadline.Token;
        try
        {
            if (await access(token) is not { Length: > 0 } key)
            {
                return new AiFailure(AiFailureReason.MissingKey, "Sign in to ChatGPT again in Settings.");
            }

            using JsonDocument schema = JsonDocument.Parse(request.AnswerSchema);
            ResponseRequest body = new(model, request.Instructions, [new Input("user", Content(request))], false, true,
                new Output(new Format("json_schema", "answer", true, schema.RootElement)),
                request.AutomaticEffort ? null : new Reasoning(request.Effort.ToString().ToLowerInvariant()));
            using HttpRequestMessage message = new(HttpMethod.Post, ChatAccount.Resource + "/responses")
            {
                Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(body, ResponseJson.Default.ResponseRequest)),
            };
            message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            using HttpResponseMessage response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, token);
            if (!response.IsSuccessStatusCode)
            {
                return new AiFailure(AiFailureReason.InvalidRequest, response.StatusCode == HttpStatusCode.BadRequest
                    && body.Reasoning is not null ? "Check the ChatGPT model or try Auto effort."
                    : "Check your ChatGPT plan, model and sign-in.");
            }

            await using Stream stream = await response.Content.ReadAsStreamAsync(token);
            using ResponseStream limited = new(stream);
            var events = SseParser.Create(limited, static (_, data) =>
                JsonSerializer.Deserialize(data, ResponseJson.Default.ResponseEvent));
            StringBuilder text = new();
            await foreach (var item in events.EnumerateAsync(token))
            {
                switch (item.Data?.Type)
                {
                    case "response.output_text.delta" when item.Data.Delta?.Length <= ResponseStream.AnswerLimit - text.Length:
                        text.Append(item.Data.Delta);
                        break;
                    case "response.completed" when text.Length > 0:
                        return new ModelAnswer(text.ToString());
                    case "response.refusal.delta" or "response.failed" or "error":
                        return new AiFailure(AiFailureReason.Refused, "ChatGPT declined or couldn't complete the request.");
                    case "response.incomplete" or "response.output_text.delta":
                        return new AiFailure(AiFailureReason.UnusableAnswer, "ChatGPT returned an incomplete response.");
                }
            }
        }
        catch (Exception e) when (e is HttpRequestException or IOException or JsonException or StorageException or FormatException
            || (e is OperationCanceledException && !cancellation.IsCancellationRequested))
        {
            // Never surface response bodies or credentials.
        }

        return new AiFailure(AiFailureReason.Unreachable, "The ChatGPT response didn't finish. Try again.");
    }

    private static JsonNode Content(ModelRequest request) => request.Pictures.Count == 0
        ? JsonValue.Create(request.Input)
        : new JsonArray(
        [
            .. request.Pictures.Select(picture =>
                new JsonObject { ["type"] = "input_image", ["image_url"] = picture.DataUri }),
            new JsonObject { ["type"] = "input_text", ["text"] = request.Input },
        ]);
}

internal sealed record ResponseRequest(string Model, string Instructions, Input[] Input, bool Store, bool Stream,
    Output Text, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Reasoning? Reasoning);
internal sealed record Reasoning(string Effort);
internal sealed record Input(string Role, JsonNode Content);
internal sealed record Output(Format Format);
internal sealed record Format(string Type, string Name, bool Strict, JsonElement Schema);
internal sealed record ResponseEvent(string? Type, string? Delta);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(ResponseRequest))]
[JsonSerializable(typeof(ResponseEvent))]
internal sealed partial class ResponseJson : JsonSerializerContext;
