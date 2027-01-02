using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class ProviderDiscoveryTests
{
    [Fact]
    public async Task Uses_the_configured_account_and_searches_the_selected_edition_without_sending_contact_fields()
    {
        using TemporaryFolder folder = new();
        CancellationToken token = TestContext.Current.CancellationToken;
        Connection account = new(Provider.ChatGPT, "selected-model");
        CvDocument general = Document("Designer");
        await new PreferencesStore(folder.Data).SaveAsync(new Preferences { Connection = account, General = general }, token);
        JobApplication job = JobApplication.Start(new("Advert"), Sample.Brief, Sample.Cv, DateTimeOffset.UtcNow)
            with { Edition = Document("Editor") };
        await new ApplicationStore(folder.Data).SaveAsync(job, token);
        Probe probe = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, providers: new SettingsProviders { Research = probe });
        host.Press("Discover", Role.Tab);
        host.Click("Job search", Role.TextField);
        host.Type("Leeds");
        Assert.NotEmpty(host.FindAll("ChatGPT · plan usage, no API key · selected-model"));
        host.Press("Starting CV", Role.ComboBox);
        host.Press("General CV", Role.Option);
        host.Press("Find jobs");
        Assert.Equal(account, probe.Used);
        Assert.Contains("Designer", probe.Input);
        Assert.DoesNotContain("Hidden", probe.Input);
        Assert.DoesNotContain("example.com", probe.Input);
        host.Press("Edit search");
        host.Press("Starting CV", Role.ComboBox);
        host.Press("Platform engineer", Role.Option);
        host.Press("Find jobs");
        Assert.Contains("Kubernetes", probe.Input);
        host.Press("Edit search");
        host.Press("Use saved edits", Role.Checkbox);
        host.Press("AI provider", Role.ComboBox);
        host.Press("OpenAI (API key)", Role.Option);
        Assert.NotEmpty(host.FindAll("Up to 3 web searches (about $0.03 at standard rates) plus token charges."));
        host.Press("Find jobs");
        Assert.Equal(Provider.OpenAI, probe.Used?.Provider);
        Assert.Contains("Editor", probe.Input);
        Assert.DoesNotContain("Kubernetes", probe.Input);
        Assert.Equal(account, (await new PreferencesStore(folder.Data).LoadAsync(token)).Connection);
    }

    [Fact]
    public async Task Dropping_a_file_keeps_the_profile_intact_and_sends_only_the_reviewed_focus()
    {
        using TemporaryFolder folder = new();
        string path = Path.Combine(folder.Data.Path, "private-file.txt");
        CancellationToken token = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(path, "Ada Example\nada@example.org\nSkills\nRust, Zig", token);
        await new ProfileStore(folder.Data).SaveAsync(Sample.Profile, token);
        Probe probe = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, research: probe);
        host.Press("Discover", Role.Tab);
        host.DropFiles(600, 400, [path]);
        host.Settle();
        Assert.Null(probe.Input);
        host.Click("Job search", Role.TextField);
        host.Type("Remote");
        host.Press("Find jobs");
        Assert.Equal("Search: Remote\nCareer focus: Rust, Zig", probe.Input);
        Assert.Equivalent(Sample.Profile, await new ProfileStore(folder.Data).LoadAsync(token));
    }

    [Fact]
    public async Task Saves_a_manual_search_then_enables_pauses_and_deletes_its_schedule()
    {
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        CancellationToken token = TestContext.Current.CancellationToken;
        Probe probe = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, research: probe);
        host.Press("Discover", Role.Tab);
        host.Click("Job search", Role.TextField);
        host.Type("Remote roles");
        host.Press("Save search");
        host.Click("Search name", Role.TextField);
        host.Type("Remote");
        host.Press("Save changes");
        Assert.Null(probe.Input);
        Assert.Equal(0, Assert.Single((await store.LoadAsync(token)).Discovery.Plans).Hours);
        const string tray = "CV Care scheduled searches";
        Assert.Empty(host.FindAll(tray));
        host.Press("Edit Remote");
        host.Press("Frequency", Role.ComboBox);
        host.Press("Every 4 hours", Role.Option);
        host.Press("Save and enable");
        host.WaitFor(() => probe.Input is not null);
        host.Settle();
        var discovery = (await store.LoadAsync(token)).Discovery;
        Assert.Equal(4, Assert.Single(discovery.Plans).Hours);
        Assert.True(Assert.Single(discovery.History).Automatic);
        Assert.Equal(1, discovery.Unread);
        Assert.Empty(host.FindAll("1 new in Discover · Remote"));
        host.ReturnFromTray(tray);
        host.Press("Pause Remote");
        Assert.Empty(host.FindAll(tray));
        Assert.True(Assert.Single((await store.LoadAsync(token)).Discovery.Plans).Paused);
        host.Press("Delete Remote");
        host.Press("Delete");
        Assert.Empty((await store.LoadAsync(token)).Discovery.Plans);
    }

    [Fact]
    public async Task Inbox_shows_ten_visible_matches_at_a_time_and_refreshes_saved_and_dismissed_jobs()
    {
        using TemporaryFolder folder = new();
        Opportunity[] jobs = [.. Enumerable.Range(0, 12).Select(i => new Opportunity($"Job {i}", $"https://jobs.example.org/{i}", "Go"))];
        Preferences prefs = new() { Discovery = new DiscoveryState { Inbox = jobs }, DismissedJobs = [jobs[0].Identity] };
        await new PreferencesStore(folder.Data).SaveAsync(prefs, TestContext.Current.CancellationToken);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, research: new Probe());
        host.Press("Discover", Role.Tab);
        host.Press("Inbox", Role.Tab);
        Assert.Empty(host.FindAll("Review Job 0"));
        Assert.NotEmpty(host.FindAll("Review Job 10"));
        Assert.Empty(host.FindAll("Review Job 11"));
        host.Press("Show more jobs");
        Assert.NotEmpty(host.FindAll("Review Job 11"));
        host.Press("Save Job 11");
        Assert.NotEmpty(host.FindAll("Unsave Job 11"));
        host.JobAction("Job 10", "Dismiss");
        Assert.Empty(host.FindAll("Review Job 10"));
    }

    [Fact]
    public async Task Runs_on_open_outside_Discover_with_the_saved_account_even_when_the_default_changes()
    {
        using TemporaryFolder folder = new();
        SearchSpec spec = new("Cloud jobs", "Kubernetes", CvSource.Profile, null, Provider.ChatGPT, "chosen", "");
        SearchPlan plan = new(Guid.NewGuid(), "Platform", spec, -1, 2);
        Preferences settings = new() { Connection = Connection.Default(Provider.Claude), Discovery = new DiscoveryState().Put(plan) };
        await new PreferencesStore(folder.Data).SaveAsync(settings, TestContext.Current.CancellationToken);
        Probe probe = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, providers: new SettingsProviders { Research = probe });
        host.Settle();
        Assert.Equal(spec.Connection, probe.Used);
        Assert.Equal(spec.Input, probe.Input);
        Assert.NotEmpty(host.FindAll("1 new in Discover · Platform"));
        host.Press("Discover", Role.Tab);
        Assert.Empty(host.FindAll("1 new in Discover · Platform"));
        host.Advance(3601, 3601);
        host.Settle();
        Assert.Equal(1, probe.Calls);
    }

    [Fact]
    public async Task An_inbox_from_one_search_uses_the_original_cv_when_reopened()
    {
        using TemporaryFolder folder = new();
        SearchOrigin origin = new(Guid.NewGuid(), "Design", "General CV", null, DateTimeOffset.UtcNow)
            { Kind = CvSource.General };
        Opportunity vacancy = new("Designer", "https://example.org/123", "Design") { Origin = origin };
        Preferences prefs = new() { General = Document("Designer"), Discovery = new() { Inbox = [vacancy] } };
        await new PreferencesStore(folder.Data).SaveAsync(prefs, TestContext.Current.CancellationToken);
        Probe probe = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, research: probe);
        host.Press("Discover", Role.Tab);
        host.Press("Inbox", Role.Tab);
        Assert.NotEmpty(host.FindAll("In this CV · Designer"));
        Assert.NotEmpty(host.FindAll("Design · General CV"));
        Assert.Equal(0, probe.Calls);
    }

    private static CvDocument Document(string headline) => new(
        [new Paragraph(Ink.Headline, headline), new Paragraph(Ink.Contact, "ada@example.com")],
        [new PaperSection("Skills", false, [new PaperItem([new Paragraph(Ink.Skill, "Hidden", false)])])],
        PaperStyle.Classic);

    private sealed class Probe : IWebResearch
    {
        public int Calls { get; private set; }
        public Connection? Used { get; private set; }
        public string? Input { get; private set; }
        public Task<DiscoveryResult> SearchAsync(Connection connection, string request, CancellationToken cancellation)
        {
            Calls++;
            Used = connection;
            Input = request;
            Opportunity job = new("Engineer", "https://jobs.example.org/1", "Build services.");
            return Task.FromResult<DiscoveryResult>(new Findings([job], 1, 50, 20, false));
        }
    }
}
