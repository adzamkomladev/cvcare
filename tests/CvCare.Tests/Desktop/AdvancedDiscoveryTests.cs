using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Jobs;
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
        host.Press("Watch employer");
        host.Click("Employer name", Role.TextField);
        host.Type("Globex");
        host.Click("Job search", Role.TextField);
        host.Type("Leeds");
        host.Press("Save search");
        host.Press("Save changes");
        Assert.Empty(probe.Inputs);
        host.Press("Run Globex");
        Assert.NotEmpty(host.FindAll("Review Engineer at Globex"));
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
        host.Press("Find similar to Engineer at Globex");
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
        host.Press("Explore careers");
        host.Click("Career focus", Role.TextField);
        host.Type("C#");
        Assert.Empty(probe.Inputs);
        host.Press("Find jobs");
        string input = Assert.Single(probe.Inputs);
        Assert.Contains("C#", input);
        Assert.Contains("transferable", input);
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
