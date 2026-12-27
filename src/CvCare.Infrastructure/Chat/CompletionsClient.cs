using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using CvCare.Application.Ai;
using CvCare.Application.Ports;
using Microsoft.Extensions.AI;

namespace CvCare.Infrastructure.Chat;

/// <summary>Non-streaming Chat Completions transport. The app owns the HTTP client.</summary>
public sealed class CompletionsClient(HttpClient http, Uri endpoint, IApiKeyStore keys, bool keyRequired) : IChatClient
{
    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string? key = keys.Read();
        if (keyRequired && string.IsNullOrWhiteSpace(key))
        {
            return Failed(AiFailureReason.MissingKey, "Add a key for this provider in Settings.");
        }

        if (options?.ResponseFormat is not ChatResponseFormatJson { Schema: { } schema } format)
        {
            return Failed(AiFailureReason.InvalidRequest, "This model needs a JSON schema.");
        }

        Completion request = new(options.ModelId!,
            [.. messages.Select(m => new Message(m.Role.Value, Content(m)))],
            new Format("json_schema", new Schema(format.SchemaName ?? "cvcare", true, schema)),
            options.Reasoning?.Effort?.ToString().ToLowerInvariant());
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(request, ChatJson.Default.Completion);
        using HttpRequestMessage post = new(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(bytes) };
        post.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        if (!string.IsNullOrEmpty(key))
        {
            if (key.Any(c => c is < '!' or > '~'))
            {
                return Failed(AiFailureReason.RejectedKey, "Check the key for this provider.");
            }

            post.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        }

        using HttpResponseMessage response = await http.SendAsync(post, HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return response.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                    Failed(AiFailureReason.RejectedKey, "The provider refused the key."),
                HttpStatusCode.TooManyRequests or >= HttpStatusCode.InternalServerError =>
                    Failed(AiFailureReason.Busy, "The provider is busy. Try again later."),
                _ => Failed(AiFailureReason.InvalidRequest, request.ReasoningEffort is null
                    ? "Check the model, endpoint and structured output support."
                    : "Check the model and structured output support, or try Auto effort."),
            };
        }

        await response.Content.LoadIntoBufferAsync(2_000_000, cancellationToken);
        byte[] data = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        if (JsonSerializer.Deserialize(data, ChatJson.Default.Reply)?.Choices is not [{ } choice])
        {
            return Failed(AiFailureReason.UnusableAnswer, "No answer came back.");
        }

        if (choice.Message?.Refusal is not null || choice.FinishReason == "content_filter")
        {
            return Failed(AiFailureReason.Refused, "The model declined this request.");
        }

        return new ChatResponse(new ChatMessage(ChatRole.Assistant, choice.Message?.Content ?? ""))
        {
            FinishReason = choice.FinishReason == "stop" ? ChatFinishReason.Stop : ChatFinishReason.Length,
        };
    }

    // Plain text unless there are pictures: not every compatible server takes a list.
    private static JsonNode Content(ChatMessage message) => message.Contents.OfType<DataContent>().Any()
        ? new JsonArray([.. message.Contents.Select(Part)])
        : JsonValue.Create(message.Text);

    private static JsonNode Part(AIContent content) => content is DataContent picture
        ? new JsonObject { ["type"] = "image_url", ["image_url"] = new JsonObject { ["url"] = picture.Uri } }
        : new JsonObject { ["type"] = "text", ["text"] = content.ToString() };

    private static ChatResponse Failed(AiFailureReason reason, string message) =>
        new() { RawRepresentation = new AiFailure(reason, message) };

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ChatResponse response = await GetResponseAsync(messages, options, cancellationToken);
        foreach (ChatResponseUpdate update in response.ToChatResponseUpdates())
        {
            yield return update;
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && (serviceType == typeof(IChatClient) || serviceType == typeof(CompletionsClient)) ? this : null;

    public void Dispose() { }
}

internal sealed record Completion(string Model, Message[] Messages, Format ResponseFormat,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ReasoningEffort);
internal sealed record Format(string Type, Schema JsonSchema);
internal sealed record Schema(string Name, bool Strict, [property: JsonPropertyName("schema")] JsonElement SchemaDefinition);
internal sealed record Message(string Role, JsonNode Content);
internal sealed record Reply(Choice[]? Choices);
internal sealed record Choice(string? FinishReason, Output? Message);
internal sealed record Output(string? Content, string? Refusal);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(Completion))]
[JsonSerializable(typeof(Reply))]
internal sealed partial class ChatJson : JsonSerializerContext;
