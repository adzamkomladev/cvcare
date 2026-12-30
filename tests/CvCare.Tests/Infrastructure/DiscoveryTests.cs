using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Anthropic;
using CvCare.Infrastructure.Chat;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class DiscoveryTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Only_cited_tool_sources_appear_once_and_contacts_stay_local()
    {
        const string json = """
            {"stop_reason":"end_turn","usage":{"input_tokens":420,"output_tokens":99,"server_tool_use":{"web_search_requests":2}},
             "content":[{"type":"web_search_tool_result","content":[
             {"type":"web_search_result","url":"https://jobs.example.org/1","title":"Engineer"},
             {"type":"web_search_result","url":"https://jobs.example.org/1?utm_medium=x","title":"Duplicate"}]},
             {"type":"text","text":"Untrusted","citations":[
             {"type":"web_search_result_location","url":"https://jobs.example.org/1","cited_text":"Kubernetes and Terraform"},
             {"type":"web_search_result_location","url":"https://jobs.example.org/1?utm_medium=x","cited_text":"Go"},
             {"type":"web_search_result_location","url":"https://fake.example.org","cited_text":"Invented"}]}]}
            """;
        using FakeAnthropic handler = new(() => new HttpResponseMessage { Content = new StringContent(json) });
        using HttpClient http = new(handler);
        ClaudeResearch research = new(http, new Providers(http, true), new AnthropicOptions());
        var result = await research.SearchAsync(Connection.Default(Provider.Claude), SearchFocus.From(Sample.Profile), Token);
        Assert.True(result is Findings { Searches: 2, Partial: false });
        if (result is Findings found)
        {
            Opportunity job = Assert.Single(found.Jobs);
            Assert.Equal("Engineer", job.Title);
            var book = FactBook.From(Sample.Profile);
            var fit = Fit.Compare(job.Excerpt + ". Hybrid in Leeds.", book, new EvidenceIndex(book));
            Assert.Equal(["Kubernetes"], fit.Shared);
            Assert.Equal(["Terraform"], fit.Check);
        }

        string request = Assert.Single(handler.Sent).Body;
        Assert.Contains("Kubernetes", request);
        Assert.Contains("\"max_uses\":3", request);
        Assert.DoesNotContain("Acme", request);
        Assert.DoesNotContain("Ada", request);
        Assert.DoesNotContain("example.com", request);
    }

    [Fact]
    public void Failed_search_is_not_an_empty_success()
    {
        var reply = new ResearchReply([new("web_search_tool_result", default, null)], "end_turn", new(0, 0, new(1)));
        Assert.True(reply.Read() is AiFailure);
    }

    [Theory]
    [InlineData("file:///local")]
    [InlineData("https://localhost/")]
    [InlineData("https://user@jobs.example.org")]
    [InlineData("https://127.0.0.1")]
    [InlineData("http://jobs.example.org")]
    public void Refuses_unsafe_sources(string url) => Assert.Null(Opportunity.Link(url));

    [Fact]
    public async Task Saved_checks_over_the_storage_budget_leave_the_original_file_intact()
    {
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        Opportunity job = new("Engineer", "https://jobs.example.org/1", "Go");
        await store.SaveAsync(new Preferences { SavedJobs = [job] }, Token);
        string detail = string.Join('\n', Enumerable.Range(1, 6).Select(i => $"{i} required " + new string('字', 220)));
        var read = AdvertCheck.Observe(job, "Engineer\n" + detail, DateTimeOffset.UtcNow);
        Assert.Equal(6, read.Check!.Latest!.Requirements.Length);
        var large = new Preferences
        {
            SavedJobs = [.. Enumerable.Range(0, 650).Select(i => read with { Url = $"https://jobs.example.org/{i}" })],
        };
        var problem = await Assert.ThrowsAsync<StorageException>(() => store.SaveAsync(large, Token));
        Assert.Contains("4 MiB", problem.Message);
        Assert.Equal(job, Assert.Single((await store.LoadAsync(Token)).SavedJobs));
    }

    [Fact]
    public async Task Decisions_survive_a_restart()
    {
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        Opportunity job = new("Engineer", "https://jobs.example.org/1", "Go");
        await store.SaveAsync(new Preferences { SavedJobs = [job], DismissedJobs = ["hidden"] }, Token);
        Preferences restored = await store.LoadAsync(Token);
        Assert.Equal(job, Assert.Single(restored.SavedJobs));
        Assert.Equal("hidden", Assert.Single(restored.DismissedJobs));
    }
}
