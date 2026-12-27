using System.Net;
using CvCare.Application.Ai;

namespace CvCare.Infrastructure.Anthropic;

/// <summary>Puts the API's errors into CvCare's terms. It goes by status and error type; the API's own messages are
/// for people and may change.</summary>
internal static class Failures
{
    public static AiFailure FromResponse(HttpResponseMessage response) => (int)response.StatusCode switch
        {
            (int)HttpStatusCode.Unauthorized or (int)HttpStatusCode.Forbidden =>
                new(AiFailureReason.RejectedKey, "Anthropic didn't accept the API key. Check it in Settings."),
            (int)HttpStatusCode.PaymentRequired =>
                new(AiFailureReason.OutOfCredit, "The Anthropic account has a billing problem. Check it in the Console."),
            (int)HttpStatusCode.TooManyRequests or >= 500 => Busy(),
            _ => new(
                AiFailureReason.InvalidRequest,
                $"Anthropic couldn't process the request (HTTP {(int)response.StatusCode}). Check the model in Settings."),
        };

    public static AiFailure FromStream(ApiError error) => error.Type switch
    {
        "overloaded_error" or "rate_limit_error" or "api_error" or "timeout_error" => Busy(),
        _ => new(AiFailureReason.InvalidRequest, "Anthropic couldn't process the request."),
    };

    public static AiFailure ConnectionLost() =>
        new(AiFailureReason.Unreachable, "The connection to Anthropic was lost. Check the network and try again.");

    public static AiFailure NoKey() =>
        new(AiFailureReason.MissingKey, "Add an Anthropic API key in Settings to use the AI.");

    private static AiFailure Busy() =>
        new(AiFailureReason.Busy, "Anthropic is busy, or this key has reached its limit. Try again in a minute.");

}
