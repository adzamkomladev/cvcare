using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class ManualDiscoveryTests
{
    [Fact]
    public void Empty_history_returns_to_the_unfinished_search_without_sending_it()
    {
        using TemporaryFolder folder = new();
        Search search = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, research: search);
        host.Press("Discover", Role.Tab);
        host.Click("Job search", Role.TextField);
        host.Type("Remote jobs");
        host.Press("History", Role.Tab);
        host.Press("Go to search");
        Assert.Null(search.Request);
        host.Press("Find jobs");
        Assert.Contains("Remote jobs", search.Request);
        host.Press("History", Role.Tab);
        Assert.NotEmpty(host.FindAll("1 web call · 30 input and 40 output tokens"));
    }

    [Fact]
    public void Search_details_and_extra_actions_are_local_and_reversible()
    {
        using TemporaryFolder folder = new();
        Search search = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, adverts: search, research: search);
        host.Press("Discover", Role.Tab);
        host.Click("Job search", Role.TextField);
        host.Type("Remote jobs");
        host.Press("Find jobs");
        const string usage = "1 search · 30 input and 40 output tokens";
        Assert.Empty(host.FindAll(usage));
        host.Press("Search details");
        Assert.NotEmpty(host.FindAll(usage));
        host.Press("Hide details");
        Assert.Empty(host.FindAll(usage));

        Assert.Empty(host.FindAll("Find similar"));
        host.Press("More actions for Engineer");
        Assert.NotEmpty(host.FindAll("Find similar"));
        host.Key(Keys.Escape);
        host.Settle();
        Assert.Empty(host.FindAll("Find similar"));
        host.Press("Save Engineer");
        host.Press("Saved jobs", Role.Tab);
        host.Press("More actions for Engineer");
        Assert.Empty(host.FindAll("Dismiss"));
        host.Press("Compare CVs", Role.MenuItem);
        Assert.NotEmpty(host.FindAll("CV comparison"));
        host.Press("Hide comparison");
        Assert.Empty(host.FindAll("CV comparison"));
        Assert.Null(search.Fetched);
    }

    [Fact]
    public async Task Search_is_manual_and_only_the_reviewed_source_reaches_tailoring()
    {
        using TemporaryFolder folder = new();
        await new ProfileStore(folder.Data).SaveAsync(Sample.Profile, TestContext.Current.CancellationToken);
        Search search = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, adverts: search, research: search);
        host.Click("Discover", Role.Tab);
        host.Settle();
        Assert.Null(search.Request);
        host.Click("Job search", Role.TextField);
        host.Type("Remote platform jobs");
        host.Click("Find jobs", Role.Button);
        host.WaitFor(() => host.FindAll("Review Engineer").Count > 0);
        Assert.Contains("Kubernetes", search.Request);
        Assert.DoesNotContain("Ada Example", search.Request);
        Assert.Null(search.Fetched);
        host.JobAction("Engineer", "Dismiss");
        host.WaitFor(() => host.FindAll("Undo").Count > 0);
        host.Click("Undo", Role.Button);
        host.WaitFor(() => host.FindAll("Save Engineer").Count > 0);
        host.Click("Save Engineer", Role.Button);
        host.WaitFor(() => host.FindAll("Unsave Engineer").Count > 0);
        host.Click("Review Engineer", Role.Button);
        host.WaitFor(() => host.FindAll("Open in Tailor a CV").Count > 0);
        Assert.Equal(Search.Url, search.Fetched);
        host.Click("Open in Tailor a CV", Role.Button);
        host.Settle();
        host.Click("Tailor my CV", Role.Button);
        host.WaitFor(() => host.FindAll("Save application").Count > 0);
        host.Click("Save application", Role.Button);
        host.WaitFor(() => host.FindAll("Edit and export").Count > 0);
        var stored = await new ApplicationStore(folder.Data).ListAsync(TestContext.Current.CancellationToken);
        var posting = Assert.Single(stored.Applications).Posting;
        Assert.Equal(Sample.AdvertText, posting.Text);
        Assert.Equal(Search.Url, posting.Source?.Url);
        Assert.Equal("One-off search", posting.Source?.Origin?.Search);
        host.Press("Discover", Role.Tab);
        host.Press("Resume draft for Engineer");
        host.Press("Advert", Role.Tab);
        Assert.NotEmpty(host.FindAll("One-off search"));
        Assert.NotEmpty(host.FindAll("Open jobs.example.org"));
        host.Press("Status", Role.ComboBox);
        host.Press("Applied", Role.Option);
        host.Press("Discover", Role.Tab);
        Assert.NotEmpty(host.FindAll("Open application for Engineer"));
    }

    [Fact]
    public void Review_preserves_an_unfinished_advert()
    {
        using TemporaryFolder folder = new();
        Search search = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, adverts: search, research: search);
        host.Press("Tailor a CV", Role.Tab);
        host.Click("Job advert", Role.TextField);
        host.Type("My unfinished application");
        host.Press("Discover", Role.Tab);
        host.Click("Job search", Role.TextField);
        host.Type("Backend");
        host.Press("Find jobs");
        host.Press("Review Engineer");
        host.Press("Hide advert");
        Assert.Empty(host.FindAll("Open in Tailor a CV"));
        host.Press("Review Engineer");
        host.Press("Open in Tailor a CV");
        Assert.NotEmpty(host.FindAll("Finish or clear the existing job in Tailor a CV before opening another advert."));
    }

    [Fact]
    public void Cancel_ignores_late_results()
    {
        using TemporaryFolder folder = new();
        Search search = new() { Delay = true };
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, research: search);
        host.Click("Discover", Role.Tab);
        host.Click("Job search", Role.TextField);
        host.Type("Remote");
        host.Click("Find jobs", Role.Button);
        host.WaitFor(() => host.FindAll("Cancel search").Count > 0);
        host.Settle(work: false);
        var button = Assert.Single(host.FindAll("Cancel search")).Bounds;
        host.Click(button.X + 10, button.Y + 10);
        Assert.True(search.Token.IsCancellationRequested);
        search.Pending.SetResult(new Findings([], 1, 30, 40, false));
        host.WaitFor(() => host.FindAll("Find jobs").Count > 0);
        Assert.Empty(host.FindAll("No new matches"));
    }

    private sealed class Search : IWebResearch, IAdvertReader
    {
        internal const string Url = "https://jobs.example.org/one";
        public string? Request { get; private set; }
        public string? Fetched { get; private set; }
        public bool Delay { get; init; }
        public CancellationToken Token { get; private set; }
        public TaskCompletionSource<DiscoveryResult> Pending { get; } = new();

        public Task<DiscoveryResult> SearchAsync(Connection connection, string request, CancellationToken cancellation)
        {
            Request = request;
            Token = cancellation;
            return Delay ? Pending.Task : Task.FromResult<DiscoveryResult>(
                new Findings([new Opportunity("Engineer", Url, "Go and Kubernetes")], 1, 30, 40, false));
        }

        public Task<ReadResult> FetchAsync(string address, CancellationToken cancellation)
        {
            Fetched = address;
            return Task.FromResult<ReadResult>(new SourceText(Sample.AdvertText));
        }
    }
}
