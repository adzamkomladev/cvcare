using System.Net;
using System.Text.Json;
using CvCare.Application.Ai;

namespace CvCare.Infrastructure.Anthropic;

/// <summary>Puts the API's errors into CvCare's terms. It goes by status and error type; the API's own messages are
/// for people and may change.</summary>
internal static class Failures
{
    public static async Task<AiFailure> FromResponseAsync(HttpResponseMessage response, CancellationToken cancellation) =>
        (int)response.StatusCode switch
        {
            (int)HttpStatusCode.Unauthorized or (int)HttpStatusCode.Forbidden =>
                new(AiFailureReason.RejectedKey, "Anthropic didn't accept the API key. Check it in Settings."),
            (int)HttpStatusCode.PaymentRequired =>
                new(AiFailureReason.OutOfCredit, "The Anthropic account has a billing problem. Check it in the Console."),
            (int)HttpStatusCode.TooManyRequests or >= 500 => Busy(),
            _ => new(
                AiFailureReason.InvalidRequest,
                $"Anthropic couldn't process the request: {await DetailAsync(response, cancellation)}"),
        };

    public static AiFailure FromStream(ApiError error) => error.Type switch
    {
        "overloaded_error" or "rate_limit_error" or "api_error" or "timeout_error" => Busy(),
        _ => new(AiFailureReason.InvalidRequest, $"Anthropic couldn't process the request: {error.Message}"),
    };

    public static AiFailure ConnectionLost() =>
        new(AiFailureReason.Unreachable, "The connection to Anthropic was lost. Check the network and try again.");

    public static AiFailure NoKey() =>
        new(AiFailureReason.MissingKey, "Add an Anthropic API key in Settings to use the AI.");

    private static AiFailure Busy() =>
        new(AiFailureReason.Busy, "Anthropic is busy, or this key has reached its limit. Try again in a minute.");

    private static async Task<string> DetailAsync(HttpResponseMessage response, CancellationToken cancellation)
    {
        try
        {
            await using Stream body = await response.Content.ReadAsStreamAsync(cancellation);
            ErrorReply? reply =
                await JsonSerializer.DeserializeAsync(body, AnthropicJson.Default.ErrorReply, cancellation);
            return reply?.Error?.Message ?? $"HTTP {(int)response.StatusCode}";
        }
        catch (JsonException)
        {
            return $"HTTP {(int)response.StatusCode}";
        }
    }
}
