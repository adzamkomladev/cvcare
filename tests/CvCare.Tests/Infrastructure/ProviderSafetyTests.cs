using CvCare.Application.Ai;
using CvCare.Infrastructure.Anthropic;
using CvCare.Infrastructure.SignIn;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class ProviderSafetyTests
{
    private static readonly ModelRequest Request = new("instructions", "advert", "{}", Effort.Low);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("http://example.org")]
    [InlineData("https://user@example.org")]
    [InlineData("https://example.org/?key=example")]
    [InlineData("file:///tmp/example")]
    [InlineData("relative")]
    public async Task Untrusted_gateway_configuration_cannot_receive_the_key(string url)
    {
        FakeAnthropic server = new(() => FakeAnthropic.Stream("{}"));
        using HttpClient http = new(server);
        AnthropicOptions options = new() { BaseUrl = new Uri(url, UriKind.RelativeOrAbsolute) };
        AnthropicModel model = new(http, new FakeKeys("test-key"), options, TimeProvider.System);
        Assert.True(await model.AskAsync(Request, Token) is AiFailure { Reason: AiFailureReason.InvalidRequest });
        Assert.Empty(server.Sent);
    }

    [Fact]
    public async Task Streaming_answers_have_a_total_text_limit()
    {
        FakeAnthropic server = new(() => FakeAnthropic.Stream(new string('x', 1_000_001)));
        using HttpClient http = new(server);
        AnthropicModel model = new(http, new FakeKeys("test-key"), new AnthropicOptions(), TimeProvider.System);
        Assert.True(await model.AskAsync(Request, Token) is AiFailure { Reason: AiFailureReason.UnusableAnswer });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Excess_stream_data_is_refused_even_when_the_answer_itself_is_short(bool claude)
    {
        string[] answer = claude
            ? [FakeAnthropic.Delta("{}"), """{"type":"message_delta","delta":{"stop_reason":"end_turn"}}""",
                """{"type":"message_stop"}"""]
            : ["""{"type":"response.output_text.delta","delta":"{}"}""", """{"type":"response.completed"}"""];
        string[] events = [.. Enumerable.Repeat("""{"type":"ping"}""" + new string(' ', 100_000), 161), .. answer];
        using HttpClient http = new(new FakeAnthropic(() => FakeAnthropic.Events(events)));
        ILanguageModel model = claude
            ? new AnthropicModel(http, new FakeKeys("test-key"), new AnthropicOptions(), TimeProvider.System)
            : new ResponsesModel(http, _ => Task.FromResult<string?>("test"), "model");
        Assert.True(await model.AskAsync(Request, Token) is AiFailure);
    }
}
