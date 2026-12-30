using System.Net;
using System.Text.Json;
using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Infrastructure.Chat;
using CvCare.Infrastructure.SignIn;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class ResponsesResearchTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private const string Completed = """
        {"type":"response.completed","response":{"status":"completed","usage":{"input_tokens":34,"output_tokens":56},"output":[
        {"type":"web_search_call","status":"completed","action":{"type":"search","sources":[{"url":"https://jobs.example.org/1?utm_source=chatgpt.com"}]}},
        {"type":"message","content":[{"type":"output_text","text":"Go engineer [job]\nWrong [bad]","annotations":[
        {"type":"url_citation","url":"https://jobs.example.org/1","title":"Engineer","start_index":12,"end_index":17},
        {"type":"url_citation","url":"https://wrong.example.org","title":"Other","start_index":24,"end_index":28}]}]}]}}
        """;

    private static HttpResponseMessage Events(string data) =>
        FakeAnthropic.Events(data.ReplaceLineEndings(""));

    [Theory]
    [InlineData(Provider.ChatGPT)]
    [InlineData(Provider.OpenAI)]
    public async Task Uses_selected_credentials_and_cited_search_results_only(Provider provider)
    {
        using FakeAnthropic handler = new(() => Events(Completed));
        using HttpClient http = new(handler);
        ResponsesResearch research = new(http, provider, _ => Task.FromResult<string?>("sample"));
        var result = await research.SearchAsync(new Connection(provider, "chosen"), "Go in Leeds", Token);
        Assert.True(result is Findings { Searches: 1, InputTokens: 34, OutputTokens: 56, Partial: true });
        if (result is Findings found)
        {
            var job = Assert.Single(found.Jobs);
            Assert.Equal("Go engineer", job.Excerpt);
            Assert.True(job.IsSummary);
            Assert.Equal("https://jobs.example.org/1", job.Url);
        }

        var sent = Assert.Single(handler.Sent);
        Assert.Equal("https://api.openai.com/v1/responses", sent.Message.RequestUri?.AbsoluteUri);
        Assert.Equal("Bearer", sent.Message.Headers.Authorization?.Scheme);
        using var json = JsonDocument.Parse(sent.Body);
        var root = json.RootElement;
        Assert.Equal("chosen", root.GetProperty("model").GetString());
        Assert.False(root.GetProperty("store").GetBoolean());
        Assert.True(root.GetProperty("stream").GetBoolean());
        Assert.Equal("web_search", root.GetProperty("tools")[0].GetProperty("type").GetString());
        Assert.Equal(provider == Provider.OpenAI, root.TryGetProperty("max_tool_calls", out _));
    }

    [Fact]
    public async Task Streamed_items_require_completion_and_allow_citations_when_an_open_page_supplies_no_source_list()
    {
        const string call = """{"type":"response.output_item.done","item":{"type":"web_search_call","status":"completed","action":{"type":"open_page","url":"https://example.org"}}}""";
        const string message = """{"type":"response.output_item.done","item":{"type":"message","content":[{"type":"output_text","text":"Engineer [job]","annotations":[{"type":"url_citation","url":"https://jobs.example.org/1","title":"Engineer","start_index":9,"end_index":14}]}]}}""";
        const string finish = """{"type":"response.completed","response":{"status":"completed","output":[]}}""";
        using FakeAnthropic handler = new(() => FakeAnthropic.Events(call, message),
            () => FakeAnthropic.Events(call, message, finish));
        using HttpClient http = new(handler);
        ResponsesResearch research = new(http, Provider.ChatGPT, _ => Task.FromResult<string?>("sample"));
        Connection account = new(Provider.ChatGPT, "chosen");
        Assert.True(await research.SearchAsync(account, "Go", Token) is AiFailure);
        Assert.True(await research.SearchAsync(account, "Go", Token) is Findings { Jobs.Count: 1, Partial: false });
    }

    [Fact]
    public async Task Missing_session_or_wrong_billing_route_never_sends_a_request()
    {
        using FakeAnthropic handler = new();
        using HttpClient http = new(handler);
        ResponsesResearch research = new(http, Provider.ChatGPT, _ => Task.FromResult<string?>(null));
        Assert.True(await research.SearchAsync(new Connection(Provider.ChatGPT, "chosen"), "Go", Token)
            is AiFailure { Reason: AiFailureReason.MissingKey });
        Assert.True(await research.SearchAsync(Connection.Default(Provider.OpenAI), "Go", Token) is AiFailure);
        Assert.Empty(handler.Sent);
    }

    [Fact]
    public async Task Limits_errors_and_model_text_without_a_tool_call_are_not_results()
    {
        using FakeAnthropic handler = new(
            () => Events("""{"type":"response.failed","response":{"error":{"code":"subscription_sharing_usage_limit_exceeded"}}}"""),
            () => Events("""{"type":"response.completed","response":{"status":"completed","output":[]}}"""),
            () => new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("private") },
            () => Events("""{"type":"response.output_item.done"}"""));
        using HttpClient http = new(handler);
        ResponsesResearch research = new(http, Provider.ChatGPT, _ => Task.FromResult<string?>("sample"));
        Task<DiscoveryResult> Search() => research.SearchAsync(new Connection(Provider.ChatGPT, "chosen"), "Go", Token);
        Assert.True(await Search() is AiFailure { Reason: AiFailureReason.OutOfCredit });
        Assert.True(await Search() is AiFailure { Reason: AiFailureReason.UnusableAnswer });
        Assert.True(await Search() is AiFailure { Reason: AiFailureReason.InvalidRequest } rejected
            && !rejected.Message.Contains("private", StringComparison.Ordinal));
        Assert.True(await Search() is AiFailure { Reason: AiFailureReason.Unreachable });
        Assert.Equal(4, handler.Sent.Count);
    }

    [Fact]
    public void Provider_registry_separates_search_capabilities()
    {
        using HttpClient http = new();
        Providers providers = new(http);
        Assert.IsType<ResponsesResearch>(providers.ResearchFor(Provider.ChatGPT));
        Assert.IsType<ResponsesResearch>(providers.ResearchFor(Provider.OpenAI));
        Assert.Null(providers.ResearchFor(Provider.Offline));
        Assert.Null(new Providers(http, demo: true).ResearchFor(Provider.ChatGPT));
    }
}
