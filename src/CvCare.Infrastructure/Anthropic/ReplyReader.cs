using System.Net.ServerSentEvents;
using System.Text;
using System.Text.Json;
using CvCare.Application.Ai;
using CvCare.Infrastructure.Chat;

namespace CvCare.Infrastructure.Anthropic;

/// <summary>Turns a reply stream into an answer, or into the reason there isn't one.</summary>
internal static class ReplyReader
{
    /// <param name="stream">The body of a successful response.</param>
    /// <param name="onEvent">Called at each event: a sign of life.</param>
    /// <param name="cancellation">Stops the reading.</param>
    public static async Task<ModelReply> ReadAsync(Stream stream, Action onEvent, CancellationToken cancellation)
    {
        StringBuilder text = new();
        string? stopReason = null;
        using ResponseStream limited = new(stream);
        SseParser<StreamEvent?> events = SseParser.Create(limited, static (_, data) =>
            JsonSerializer.Deserialize(data, AnthropicJson.Default.StreamEvent));
        await foreach (SseItem<StreamEvent?> item in events.EnumerateAsync(cancellation))
        {
            onEvent();
            switch (item.Data)
            {
                case { Type: "content_block_start", ContentBlock.Type: "text" }:
                    // The answer is the last text block: a fallback model starts its own after another's half.
                    text.Clear();
                    break;
                case { Type: "content_block_delta", Delta: { Type: "text_delta", Text: { } more } }:
                    if (more.Length > ResponseStream.AnswerLimit - text.Length)
                    {
                        return new AiFailure(AiFailureReason.UnusableAnswer, "The answer was too long.");
                    }

                    text.Append(more);
                    break;
                case { Type: "message_delta", Delta.StopReason: { } reason }:
                    stopReason = reason;
                    break;
                case { Type: "message_stop" }:
                    return Conclude(stopReason, text.ToString());
                case { Type: "error", Error: { } error }:
                    return Failures.FromStream(error);
            }
        }

        return Failures.ConnectionLost();
    }

    private static ModelReply Conclude(string? stopReason, string text) => stopReason switch
    {
        "end_turn" when text.Length > 0 => new ModelAnswer(text),
        "refusal" => new AiFailure(AiFailureReason.Refused, "The AI declined to work on this text."),
        "max_tokens" => new AiFailure(
            AiFailureReason.UnusableAnswer, "The AI's answer was cut off. A shorter advert may help."),
        _ => new AiFailure(AiFailureReason.UnusableAnswer, "The AI's answer couldn't be used. Try again."),
    };
}
