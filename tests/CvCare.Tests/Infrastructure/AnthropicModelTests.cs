using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using CvCare.Application.Ai;
using CvCare.Infrastructure.Anthropic;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class AnthropicModelTests
{
    private static readonly ModelRequest Request = new("Do this.", "To that.", """{"type":"object"}""", Effort.Low);

    [Fact]
    public async Task The_answer_is_put_together_from_the_stream()
    {
        ModelReply reply = await AskAsync(new FakeAnthropic(() => FakeAnthropic.Stream("""{"a":1}""")));

        Assert.True(reply is ModelAnswer { Json: """{"a":1}""" });
    }

    [Fact]
    public async Task The_request_is_what_the_api_documents()
    {
        FakeAnthropic api = new(() => FakeAnthropic.Stream("{}"));
        await AskAsync(api);

        (HttpRequestMessage message, string body) = Assert.Single(api.Sent);
        JsonElement json = JsonElement.Parse(body);
        Assert.Equal("https://api.anthropic.com/v1/messages", message.RequestUri?.ToString());
        Assert.Equal("test-key", Assert.Single(message.Headers.GetValues("x-api-key")));
        Assert.Equal("2026-10-21", Assert.Single(message.Headers.GetValues("anthropic-version")));
        Assert.NotNull(message.Content?.Headers.ContentLength);
        Assert.Equal("claude-opus-5-6", json.GetProperty("model").GetString());
        Assert.True(json.GetProperty("stream").GetBoolean());
        Assert.Equal("low", json.GetProperty("output_config").GetProperty("effort").GetString());
        JsonElement format = json.GetProperty("output_config").GetProperty("format");
        Assert.Equal("json_schema", format.GetProperty("type").GetString());
        Assert.Equal("object", format.GetProperty("schema").GetProperty("type").GetString());
    }

    [Fact]
    public async Task Only_the_last_text_block_is_the_answer()
    {
        ModelReply reply = await AskAsync(new FakeAnthropic(() => FakeAnthropic.Events(
            """{"type":"content_block_start","index":0,"content_block":{"type":"text","text":""}}""",
            FakeAnthropic.Delta("half an ans"),
            """{"type":"content_block_start","index":1,"content_block":{"type":"fallback"}}""",
            """{"type":"content_block_start","index":2,"content_block":{"type":"text","text":""}}""",
            FakeAnthropic.Delta("{}"),
            """{"type":"message_delta","delta":{"stop_reason":"end_turn"}}""",
            """{"type":"message_stop"}""")));

        Assert.True(reply is ModelAnswer { Json: "{}" });
    }

    [Theory]
    [InlineData("max_tokens", AiFailureReason.UnusableAnswer)]
    [InlineData("schema_enforcement_failed", AiFailureReason.UnusableAnswer)]
    [InlineData("refusal", AiFailureReason.Refused)]
    public async Task An_unfinished_answer_is_never_used(string stopReason, AiFailureReason reason)
    {
        ModelReply reply = await AskAsync(new FakeAnthropic(() => FakeAnthropic.Stream("{}", stopReason)));

        Assert.Equal(reason, ReasonOf(reply));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, AiFailureReason.RejectedKey)]
    [InlineData(HttpStatusCode.PaymentRequired, AiFailureReason.OutOfCredit)]
    [InlineData(HttpStatusCode.BadRequest, AiFailureReason.InvalidRequest)]
    public async Task An_error_that_would_only_happen_again_is_reported_at_once(
        HttpStatusCode status, AiFailureReason reason)
    {
        FakeAnthropic api = new(() => FakeAnthropic.Error(status, "any"));

        Assert.Equal(reason, ReasonOf(await AskAsync(api)));
        Assert.Single(api.Sent);
    }

    [Fact]
    public async Task Error_details_from_a_remote_server_do_not_enter_the_cv_notes()
    {
        FakeAnthropic api = new(() => FakeAnthropic.Error(HttpStatusCode.BadRequest, "invalid"));
        ModelReply reply = await AskAsync(api);
        Assert.True(reply is AiFailure failure && !failure.Message.Contains("Details."));
    }

    [Fact]
    public async Task A_busy_service_is_tried_again()
    {
        FakeAnthropic api = new(
            () => FakeAnthropic.Error((HttpStatusCode)529, "overloaded_error"),
            () => FakeAnthropic.Events("""{"type":"error","error":{"type":"overloaded_error","message":"Busy"}}"""),
            () => FakeAnthropic.Stream("{}"));

        Assert.True(await AskAsync(api) is ModelAnswer);
        Assert.Equal(3, api.Sent.Count);
    }

    [Fact]
    public async Task A_wait_too_long_to_sit_through_is_reported()
    {
        FakeAnthropic api = new(() =>
        {
            HttpResponseMessage reply = FakeAnthropic.Error(HttpStatusCode.TooManyRequests, "rate_limit_error");
            reply.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(5));
            return reply;
        });

        Assert.Equal(AiFailureReason.Busy, ReasonOf(await AskAsync(api)));
        Assert.Single(api.Sent);
    }

    [Fact]
    public async Task A_stream_that_stops_short_is_a_lost_connection()
    {
        ModelReply reply = await AskAsync(new FakeAnthropic(() => FakeAnthropic.Events(FakeAnthropic.Delta("{}"))));

        Assert.Equal(AiFailureReason.Unreachable, ReasonOf(reply));
    }

    [Fact]
    public async Task Nothing_is_sent_without_a_key()
    {
        FakeAnthropic api = new(() => FakeAnthropic.Stream("{}"));

        Assert.Equal(AiFailureReason.MissingKey, ReasonOf(await AskAsync(api, key: null)));
        Assert.Empty(api.Sent);
    }

    [Fact]
    public async Task Single_attempt_never_retries_or_requests_another_model()
    {
        FakeAnthropic api = new(() => FakeAnthropic.Error(HttpStatusCode.TooManyRequests, "busy"));
        using HttpClient http = new(api);
        AnthropicModel model = new(http, new FakeKeys("fixture"), new(), TimeProvider.System);
        await model.AskAsync(Request with { SingleAttempt = true }, TestContext.Current.CancellationToken);
        var (message, body) = Assert.Single(api.Sent);
        Assert.False(message.Headers.Contains("anthropic-beta"));
        Assert.False(JsonElement.Parse(body).TryGetProperty("fallbacks", out _));
    }

    private static async Task<ModelReply> AskAsync(FakeAnthropic api, string? key = "test-key")
    {
        using HttpClient http = new(api);
        AnthropicOptions options = new() { RetryDelays = [TimeSpan.Zero, TimeSpan.Zero] };
        AnthropicModel model = new(http, new FakeKeys(key), options, TimeProvider.System);
        return await model.AskAsync(Request, TestContext.Current.CancellationToken);
    }

    private static AiFailureReason? ReasonOf(ModelReply reply) => reply is AiFailure failure ? failure.Reason : null;
}
