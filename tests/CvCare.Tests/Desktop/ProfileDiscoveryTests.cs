using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class ProfileDiscoveryTests
{
    [Fact]
    public async Task Profiles_are_local_until_individual_conditions_are_included()
    {
        using TemporaryFolder folder = new();
        Probe search = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, research: search);
        host.Press("Discover", Role.Tab);
        host.Press("Job preferences");
        host.Click("Profile name", Role.TextField);
        host.Type("International");
        host.Press("Add condition");
        host.Press("Condition", Role.ComboBox);
        host.Press("Eligible from", Role.Option);
        host.Click("Condition value", Role.TextField);
        host.Type("Ghana");
        host.Press("Add condition");
        host.Press("Save preferences");
        var saved = await new PreferencesStore(folder.Data).LoadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, Assert.Single(saved.JobProfiles).Rules.Length);
        Assert.Null(search.Input);
        host.Press("Preference profile", Role.ComboBox);
        host.Press("New profile…", Role.Option);
        host.Press("Cancel");
        Assert.NotEmpty(host.FindAll("Edit preferences"));
        host.Press("Choose what to share");
        host.Press("Required · Workplace · Remote", Role.Checkbox);
        host.Click("Job search", Role.TextField);
        host.Type("Engineer");
        host.Press("Find jobs");
        Assert.Contains("Required · Workplace · Remote", search.Input);
        Assert.DoesNotContain("Ghana", search.Input);
        host.Press("Refine search");
        Assert.NotEmpty(host.FindAll("Shared conditions"));
        Assert.NotEmpty(host.FindAll("Required · Workplace · Remote"));
        host.Press("Cancel refinement");
        host.Press("Sort jobs", Role.ComboBox);
        host.Press("Best for me", Role.Option);
        Assert.NotEmpty(host.FindAll("Review Engineer at Acme"));
    }

    private sealed class Probe : IWebResearch
    {
        public string? Input { get; private set; }
        public Task<DiscoveryResult> SearchAsync(Connection connection, string request, CancellationToken cancellation)
        {
            Input = request;
            return Task.FromResult<DiscoveryResult>(new Findings([new Opportunity("Engineer at Acme",
                "https://example.org/job", "Remote")], 1, 0, 0, false));
        }
    }
}
