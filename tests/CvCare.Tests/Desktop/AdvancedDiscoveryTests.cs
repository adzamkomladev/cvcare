using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class AdvancedDiscoveryTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Follow_up_preserves_the_watched_employer_and_saved_search_and_similar_is_a_new_draft()
    {
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        await store.SaveAsync(new Preferences { Connection = new Connection(Provider.ChatGPT, "test") }, Token);
        Search probe = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, providers: new SettingsProviders { Research = probe });
        host.Press("Discover", Role.Tab);
        host.SearchType("Watch employer");
        host.Click("Employer name", Role.TextField);
        host.Type("Globex");
        host.Click("Job search", Role.TextField);
        host.Type("Leeds");
        host.Press("Save search");
        host.Press("Save changes");
        Assert.Empty(probe.Inputs);
        host.Press("Run Globex");
        Assert.NotEmpty(host.FindAll("Review Engineer at Globex"));
        Assert.Equal("Globex", Assert.Single((await store.LoadAsync(Token)).Discovery.Inbox).Origin?.Search);
        Assert.Empty(host.FindAll("Review Engineer at Acme"));
        host.Press("Refine search");
        host.Click("Follow-up", Role.TextField);
        host.Type("Only remote");
        host.Press("Search again");
        Assert.Equal(2, probe.Inputs.Count);
        Assert.Contains("Only remote", probe.Inputs[1]);
        Assert.Contains("Globex", probe.Inputs[1]);
        Assert.Contains("Leeds", probe.Inputs[1]);
        Assert.Equal("Leeds", Assert.Single((await store.LoadAsync(Token)).Discovery.Plans).Spec.Query);
        host.JobAction("Engineer at Globex", "Find similar");
        Assert.Equal(2, probe.Inputs.Count);
        host.Press("Find jobs");
        Assert.Empty(host.FindAll("Review Engineer at Globex"));
        Assert.NotEmpty(host.FindAll("Review Engineer at Acme"));
        Assert.DoesNotContain("jobs.example.org", probe.Inputs[2]);
        Assert.Equal(Provider.ChatGPT, probe.Provider);
    }

    [Fact]
    public void Alternative_careers_uses_the_current_focus_and_no_implicit_runs()
    {
        using TemporaryFolder folder = new();
        Search probe = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, research: probe);
        host.Press("Discover", Role.Tab);
        host.SearchType("Explore careers");
        host.Click("Career focus", Role.TextField);
        host.Type("C#");
        Assert.Empty(probe.Inputs);
        host.Press("Find jobs");
        string input = Assert.Single(probe.Inputs);
        Assert.Contains("C#", input);
        Assert.Contains("transferable", input);
    }

    [Fact]
    public async Task Comparing_general_checked_edited_and_dropped_cvs_never_contacts_the_provider_again()
    {
        using TemporaryFolder folder = new();
        CvDocument general = new([new Paragraph(Ink.Headline, "Terraform")], [], PaperStyle.Classic);
        await new PreferencesStore(folder.Data).SaveAsync(new Preferences { General = general }, Token);
        var app = JobApplication.Start(new("Advert"), Sample.Brief, Sample.Cv, DateTimeOffset.UtcNow)
            with { Edition = new CvDocument([new Paragraph(Ink.Headline, "Go Terraform")], [], PaperStyle.Classic) };
        await new ApplicationStore(folder.Data).SaveAsync(app, Token);
        string path = Path.Combine(folder.Data.Path, "second.txt");
        await File.WriteAllTextAsync(path, "Ada Example\nSkills\nGo, Rust", Token);
        Search probe = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, research: probe);
        host.Press("Discover", Role.Tab);
        host.SearchType("Explore careers");
        host.Press("Find jobs");
        host.JobAction("Engineer at Globex", "Compare CVs");
        Assert.NotEmpty(host.FindAll("General CV · 1 of 3 terms"));
        host.Press("Add a tailored CV", Role.ComboBox);
        host.Press("Platform engineer", Role.Option);
        Assert.NotEmpty(host.FindAll("Platform engineer · Globex · Saved edits · 2 of 3 terms"));
        host.DropFiles(500, 480, [path]);
        host.Settle();
        Assert.NotEmpty(host.FindAll("second.txt · 1 of 3 terms"));
        host.Press("Clear added CVs");
        Assert.Empty(host.FindAll("second.txt · 1 of 3 terms"));
        Assert.Single(probe.Inputs);
    }

    [Fact]
    public async Task Repeated_gaps_are_local_and_downranking_is_opt_in_persistent_and_reversible()
    {
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        Search probe = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, research: probe);
        host.Press("Discover", Role.Tab);
        host.SearchType("Explore careers");
        host.Press("Find jobs");
        host.Press("Skills & preferences");
        Assert.NotEmpty(host.FindAll("2 jobs"));
        host.Press("Only adverts reviewed this session", Role.Checkbox);
        Assert.Empty(host.FindAll("2 jobs"));
        host.JobAction("Engineer at Globex", "Dismiss");
        Assert.Empty((await store.LoadAsync(Token)).Discovery.Deprioritised);
        host.Press("Show fewer Globex jobs");
        Assert.Equal("Globex", Assert.Single((await store.LoadAsync(Token)).Discovery.Deprioritised));
        host.Press("Undo");
        Assert.Empty((await store.LoadAsync(Token)).Discovery.Deprioritised);
        Assert.NotEmpty(host.FindAll("Review Engineer at Globex"));
        Assert.Single(probe.Inputs);
    }

    [Fact]
    public async Task A_selected_file_is_included_in_comparisons_after_a_follow_up()
    {
        using TemporaryFolder folder = new();
        string path = Path.Combine(folder.Data.Path, "local-cv.txt");
        await File.WriteAllTextAsync(path, "Ada Example\nSkills\nGo, Rust", Token);
        Search probe = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, research: probe);
        host.Press("Discover", Role.Tab);
        host.DropFiles(500, 480, [path]);
        host.Settle();
        host.SearchType("Explore careers");
        host.Press("Find jobs");
        Assert.NotEmpty(host.FindAll("In this CV · Go"));
        host.Press("Refine search");
        host.Click("Follow-up", Role.TextField);
        host.Type("Remote");
        host.Press("Search again");
        host.JobAction("Engineer at Globex", "Compare CVs");
        Assert.NotEmpty(host.FindAll("local-cv.txt · 1 of 3 terms"));
        Assert.All(probe.Inputs, input => Assert.DoesNotContain("local-cv", input));
        host.Press("Edit search");
        host.Press("Save search");
        host.Click("Search name", Role.TextField);
        host.Type("Rust roles");
        host.Press("Save changes");
        host.Press("Run Rust roles");
        Assert.NotEmpty(host.FindAll("In saved focus · Go"));
    }

    [Fact]
    public async Task Selecting_a_saved_edition_ranks_against_it_and_switching_cvs_is_local()
    {
        using TemporaryFolder folder = new();
        await new ProfileStore(folder.Data).SaveAsync(Sample.Profile, Token);
        var app = JobApplication.Start(new("Advert"), Sample.Brief, Sample.Cv, DateTimeOffset.UtcNow)
            with { Edition = new CvDocument([new Paragraph(Ink.Headline, "Terraform")], [], PaperStyle.Classic) };
        await new ApplicationStore(folder.Data).SaveAsync(app, Token);
        Search probe = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, research: probe);
        host.Press("Discover", Role.Tab);
        host.Press("Starting CV", Role.ComboBox);
        host.Press("Platform engineer", Role.Option);
        host.Press("Use saved edits", Role.Checkbox);
        host.SearchType("Explore careers");
        host.Press("Find jobs");
        Assert.NotEmpty(host.FindAll("In this CV · Terraform"));
        host.Press("Rank saved edits", Role.Checkbox);
        Assert.Empty(host.FindAll("In this CV · Terraform"));
        host.Press("Rank against", Role.ComboBox);
        host.Press("Career profile", Role.Option);
        Assert.Empty(host.FindAll("Rank saved edits"));
        Assert.Single(probe.Inputs);
    }

    private sealed class Search : IWebResearch
    {
        public List<string> Inputs { get; } = [];
        public Provider Provider { get; private set; }

        public Task<DiscoveryResult> SearchAsync(Connection connection, string request, CancellationToken cancellation)
        {
            Provider = connection.Provider;
            Inputs.Add(request);
            Opportunity first = new("Engineer at Globex", "https://jobs.example.org/1", "Use Terraform and Go.");
            Opportunity second = new("Engineer at Acme", "https://jobs.example.org/2", "Use Terraform. Apply by 2030-05-10.");
            return Task.FromResult<DiscoveryResult>(new Findings([first, second], 1, 12, 22, false));
        }
    }
}
