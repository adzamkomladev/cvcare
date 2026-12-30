using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class IntentDiscoveryTests
{
    private static readonly SearchSpec Spec = new("Leeds", "Go", CvSource.Profile, null, Provider.ChatGPT, "chosen", "");
    private static readonly Opportunity Job = new("Engineer at Acme", "https://example.org/1?utm_campaign=xyz", "Go in Leeds");

    [Fact]
    public void Refinements_preserve_the_provider_focus_and_all_turns_without_changing_the_original()
    {
        var first = Spec.Refine("Only remote");
        var second = first.Refine("Include part time too");
        Assert.Equal(Spec.Connection, second.Connection);
        Assert.Equal(Spec.Focus, second.Focus);
        Assert.Contains("Leeds", second.Input);
        Assert.Contains("Only remote", second.Input);
        Assert.Contains("Include part time too", second.Input);
        Assert.Equal("Search: Leeds\nCareer focus: Go", Spec.Input);
        Assert.False(Spec.Refine(new string('x', 4000)).Valid);
        Assert.Contains("transferable", (Spec with { Explore = true }).Input);
    }

    [Fact]
    public void Similar_search_keeps_the_original_link_local_and_filters_tracking_variations()
    {
        var related = Spec.Similar(Job);
        Assert.True(related.Valid);
        Assert.DoesNotContain("example.org", related.Input);
        Assert.Contains("Engineer", related.Input);
        Assert.DoesNotContain(Job.Excerpt, related.Input);
        Assert.Empty(related.Select(new Findings([Job with { Url = "https://example.org/1" }], 1, 10, 1, false)).Jobs);
        Assert.False((related with { Employer = "Acme" }).Valid);
    }

    [Fact]
    public async Task Watches_match_whole_employer_names_and_persist_as_ordinary_plans()
    {
        var watch = Spec with { Employer = "ACME" };
        Assert.True(watch.Valid);
        Assert.Contains("ACME", watch.Input);
        Assert.False((watch with { Employer = "Acme\nOther" }).Valid);
        Findings found = new([Job, Job with { Title = "Engineer at AcmeCorp", Url = "https://example.org/2" }], 2, 4, 3, false);
        Assert.Equal(Job.Title, Assert.Single(watch.Select(found).Jobs).Title);
        Assert.Equal(2, watch.Select(found).Searches);
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        var plan = new SearchPlan(Guid.NewGuid(), "Acme", watch, 4, 2);
        var preferences = new Preferences { Discovery = new DiscoveryState().Put(plan) };
        await store.SaveAsync(preferences, TestContext.Current.CancellationToken);
        var saved = await store.LoadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(plan, Assert.Single(saved.Discovery.Plans));
    }
}
