using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class PreferenceDiscoveryTests
{
    [Fact]
    public async Task Local_rules_and_rates_round_trip_without_changing_the_approved_search()
    {
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        var token = TestContext.Current.CancellationToken;
        JobPreferences profile = new(Guid.NewGuid(), "Remote", [new(JobField.Workplace, ImportanceLevel.Required, "Remote"),
            new(JobField.Salary, ImportanceLevel.Required, "USD 60000/year")])
            { Basis = CvSource.General, Conversion = new("GBP", "USD", 1.21m) };
        SearchSpec spec = new("Go", "SQL", CvSource.Profile, null, Provider.ChatGPT, "chosen", "")
            { SharedConditions = profile.Rules[0].Description };
        var prefs = new Preferences { JobProfiles = [profile], Discovery = new DiscoveryState().Put(new(Guid.NewGuid(), "Go", spec, 4, 3)) };
        await store.SaveAsync(prefs, token);
        var read = await store.LoadAsync(token);
        Assert.Equivalent(profile, Assert.Single(read.JobProfiles), strict: true);
        await store.SaveAsync(read with { JobProfiles = [] }, token);
        var frozen = Assert.Single((await store.LoadAsync(token)).Discovery.Plans).Spec;
        Assert.Equal(spec, frozen);
        Assert.Contains("Remote", frozen.Input);
        Assert.DoesNotContain("60000", frozen.Input);
        Assert.False(JobPreferences.ValidSet([profile, profile with { Id = Guid.NewGuid() }]));
        Assert.False((profile with { Rules = [.. Enumerable.Repeat(profile.Rules[0], 33)] }).Valid);
        Assert.False((profile with { Conversion = new("GBP", "USD", -1) }).Valid);
    }
}
