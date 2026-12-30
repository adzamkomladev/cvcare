using System.Net.Http.Headers;
using System.Text.Json;
using CvCare.Application.Ai;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Anthropic;

/// <summary>Asks Claude over the Messages API. It speaks HTTP itself because the official SDK needs reflection-based
/// JSON, which NativeAOT doesn't have (docs/decisions/0003).</summary>
public sealed class AnthropicModel(HttpClient http, IApiKeyStore keys, AnthropicOptions options, TimeProvider time)
    : ILanguageModel
{
    private const string ApiVersion = "2026-10-21";
    private const string FallbackBeta = "server-side-fallback-2026-07-01";

    public async Task<ModelReply> AskAsync(ModelRequest request, CancellationToken cancellation)
    {
        if (!Connection.AllowedEndpoint(options.BaseUrl))
        {
            return new AiFailure(AiFailureReason.InvalidRequest,
                "Check ANTHROPIC_BASE_URL. Use HTTPS or a local loopback address without credentials, query or fragment.");
        }

        string? key;
        try
        {
            key = keys.Read();
        }
        catch (StorageException problem)
        {
            return new AiFailure(AiFailureReason.MissingKey, problem.Message);
        }

        if (string.IsNullOrEmpty(key) || key.Any(c => c is < '!' or > '~'))
        {
            return Failures.NoKey();
        }

        for (int attempt = 0; ; attempt++)
        {
            (ModelReply reply, TimeSpan? askedToWait) = await SendAsync(request, key, cancellation);
            if (request.SingleAttempt || reply is not AiFailure { Reason: AiFailureReason.Busy }
                || attempt >= options.RetryDelays.Count
                || askedToWait > options.LongestRetryDelay)
            {
                return reply;
            }

            await Task.Delay(askedToWait ?? options.RetryDelays[attempt], time, cancellation);
        }
    }

    private async Task<(ModelReply Reply, TimeSpan? AskedToWait)> SendAsync(
        ModelRequest request, string key, CancellationToken cancellation)
    {
        using CancellationTokenSource silence = new(options.Silence, time);
        using CancellationTokenSource either =
            CancellationTokenSource.CreateLinkedTokenSource(cancellation, silence.Token);
        try
        {
            using HttpRequestMessage message = Compose(request, key);
            using HttpResponseMessage response =
                await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, either.Token);
            if (!response.IsSuccessStatusCode)
            {
                return (Failures.FromResponse(response), WaitAskedBy(response.Headers));
            }

            await using Stream body = await response.Content.ReadAsStreamAsync(either.Token);
            return (await ReplyReader.ReadAsync(body, () => silence.CancelAfter(options.Silence), either.Token), null);
        }
        catch (Exception problem) when (problem is HttpRequestException or IOException or JsonException
            || (problem is OperationCanceledException && !cancellation.IsCancellationRequested))
        {
            return (Failures.ConnectionLost(), null);
        }
    }

    private HttpRequestMessage Compose(ModelRequest request, string key)
    {
        using JsonDocument schema = JsonDocument.Parse(request.AnswerSchema);
        MessagesRequest body = new(
            options.Model,
            options.MaxTokens,
            Stream: true,
            request.Instructions,
            [new InputMessage("user", Content(request))],
            new OutputConfig(EffortName(request.Effort), new OutputFormat("json_schema", schema.RootElement.Clone())),
            Fallbacks: request.SingleAttempt ? null : "default");
        // Serialized first, so that it goes with its length: JsonContent sends chunks, which some gateways refuse.
        ByteArrayContent content = new(JsonSerializer.SerializeToUtf8Bytes(body, AnthropicJson.Default.MessagesRequest));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        HttpRequestMessage message = new(HttpMethod.Post, new Uri(options.BaseUrl!, "v1/messages")) { Content = content };
        message.Headers.Add("x-api-key", key);
        message.Headers.Add("anthropic-version", ApiVersion);
        if (!request.SingleAttempt)
        {
            message.Headers.Add("anthropic-beta", FallbackBeta);
        }

        return message;
    }

    // Pictures go first: Claude reads them better before the words about them.
    private static InputBlock[] Content(ModelRequest request) =>
    [
        .. request.Pictures.Select(picture =>
            new InputBlock("image", Source: new ImageSource("base64", picture.MediaType, picture.Data))),
        new InputBlock("text", request.Input),
    ];

    private static string EffortName(Effort effort) => effort switch
    {
        Effort.Low => "low",
        Effort.Medium => "medium",
        Effort.High => "high",
        _ => throw new ArgumentOutOfRangeException(nameof(effort)),
    };

    private TimeSpan? WaitAskedBy(HttpResponseHeaders headers) => headers.RetryAfter switch
    {
        { Delta: { } delay } => delay,
        { Date: { } date } => date - time.GetUtcNow() is { Ticks: > 0 } wait ? wait : TimeSpan.Zero,
        _ => null,
    };
}
