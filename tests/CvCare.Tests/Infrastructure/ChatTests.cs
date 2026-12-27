using System.Net;
using System.Text.Json;
using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Chat;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class ChatTests
{
    private static readonly ModelRequest Request = new("instructions", "untrusted", """{"type":"object"}""", Effort.Low);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Microsoft_chat_keeps_instructions_separate_and_requests_the_stage_schema()
    {
        FakeAnthropic server = new(() => Json("""{"choices":[{"finish_reason":"stop","message":{"content":"{}"}}]}"""));
        using HttpClient http = new(server);
        ModelReply result = await Model(http).AskAsync(Request, Token);
        Assert.True(result is ModelAnswer("{}"));
        (HttpRequestMessage post, string body) = Assert.Single(server.Sent);
        Assert.Equal("Bearer sample-key", post.Headers.Authorization?.ToString());
        using JsonDocument sent = JsonDocument.Parse(body);
        Assert.Equal("low", sent.RootElement.GetProperty("reasoning_effort").GetString());
        JsonElement messages = sent.RootElement.GetProperty("messages");
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        Assert.Equal("untrusted", messages[1].GetProperty("content").GetString());
        JsonElement format = sent.RootElement.GetProperty("response_format").GetProperty("json_schema");
        Assert.True(format.GetProperty("strict").GetBoolean());
        Assert.Equal(Request.AnswerSchema, format.GetProperty("schema").GetRawText());
    }

    [Theory]
    [InlineData("""{"choices":[{"finish_reason":"length","message":{"content":"{}"}}]}""")]
    [InlineData("""{"choices":[{"finish_reason":"stop","message":{"refusal":"no","content":"{}"}}]}""")]
    [InlineData("""{"choices":[null]}""")]
    [InlineData("nonsense")]
    public async Task Refused_truncated_and_malformed_chat_never_becomes_an_answer(string json)
    {
        using HttpClient http = new(new FakeAnthropic(() => Json(json)));
        Assert.True(await Model(http).AskAsync(Request, Token) is AiFailure);
    }

    [Fact]
    public async Task Auto_does_not_force_reasoning_on_non_reasoning_endpoints()
    {
        FakeAnthropic server = new(() => Json("""{"choices":[{"finish_reason":"stop","message":{"content":"{}"}}]}"""));
        using HttpClient http = new(server);
        await Model(http).AskAsync(Request with { AutomaticEffort = true }, Token);
        Assert.DoesNotContain("reasoning_effort", Assert.Single(server.Sent).Body);
    }

    [Fact]
    public async Task The_style_request_only_contains_style_and_prompt_and_rejects_unknown_fields()
    {
        FakeAnthropic server = new(() => Json("""
            {"choices":[{"finish_reason":"stop","message":{"content":"{\"html\":\"bad\"}"}}]}
            """));
        using HttpClient http = new(server);
        DesignResult result = await StyleDesigner.DesignAsync(PaperStyle.Classic, "make it green", Model(http), Token);
        Assert.True(result is AiFailure);
        string body = Assert.Single(server.Sent).Body;
        Assert.Contains("make it green", body);
        Assert.DoesNotContain(Sample.Profile.Contact.Email, body);
    }

    [Theory]
    [InlineData("http://provider.net/v1", false)]
    [InlineData("https://user:key@provider.net", false)]
    [InlineData("https://provider.net?key=value", false)]
    [InlineData("http://127.0.0.1:11434/v1", true)]
    [InlineData("https://provider.net/v1", true)]
    public void Only_local_http_or_clean_https_endpoints_are_accepted(string url, bool valid) =>
        Assert.Equal(valid, new Connection(Provider.Compatible, "test", url).Valid);

    private static HttpResponseMessage Json(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text) };

    private static ChatModel Model(HttpClient http) =>
        new(new CompletionsClient(http, new Uri("https://example.test/v1/chat/completions"), new FakeKeys("sample-key"), true),
            "test-model");
}
