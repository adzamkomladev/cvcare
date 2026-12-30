using System.Text.Json;
using System.Text.Json.Serialization;

namespace CvCare.Infrastructure.Anthropic;

// The parts of the Messages API that CvCare sends and reads. Anything else in a reply is skipped.

internal sealed record MessagesRequest(
    string Model,
    int MaxTokens,
    bool Stream,
    string System,
    IReadOnlyList<InputMessage> Messages,
    OutputConfig OutputConfig,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Fallbacks);

internal sealed record InputMessage(string Role, IReadOnlyList<InputBlock> Content);

/// <summary>Words or a picture: each kind fills in its own property.</summary>
internal sealed record InputBlock(
    string Type,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Text = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ImageSource? Source = null);

internal sealed record ImageSource(string Type, string MediaType, ReadOnlyMemory<byte> Data);

internal sealed record OutputConfig(string Effort, OutputFormat Format);

internal sealed record OutputFormat(string Type, JsonElement Schema);

/// <summary>Any event of the reply stream: each kind fills in its own properties.</summary>
internal sealed record StreamEvent(string Type, ContentBlock? ContentBlock, StreamDelta? Delta, ApiError? Error);

internal sealed record ContentBlock(string Type);

internal sealed record StreamDelta(string? Type, string? Text, string? StopReason);

internal sealed record ApiError(string Type);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(MessagesRequest))]
[JsonSerializable(typeof(StreamEvent))]
internal sealed partial class AnthropicJson : JsonSerializerContext;
