using CvCare.Application.Ports;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class ComparisonDiscoveryTests
{
    [Fact]
    public async Task Compare_two_to_four_distinct_saved_jobs_locally_and_inspect_readiness_without_losing_selection()
    {
        using TemporaryFolder folder = new();
        var jobs = Enumerable.Range(1, 5).Select(i => AdvertCheck.Observe(new($"Engineer at Co{i}",
            $"https://jobs.example.org/{i}", "Go"), $"Engineer at Co{i}\nRemote worldwide. USD {i}0000/year.", DateTimeOffset.UtcNow));
        await new PreferencesStore(folder.Data).SaveAsync(new Preferences { SavedJobs = [.. jobs] }, TestContext.Current.CancellationToken);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts);
        host.Press("Discover", Role.Tab);
        host.Press("Saved jobs", Role.Tab);
        host.Press("Compare jobs");
        for (int i = 1; i <= 4; i++)
        {
            host.Press($"Engineer at Co{i}", Role.Checkbox);
        }
        host.Press("Compare selected");
        Assert.NotEmpty(host.FindAll("USD 10000/year"));
        Assert.Empty(host.FindAll("USD 50000/year"));
        host.Press("Differences only", Role.Checkbox);
        Assert.Empty(host.FindAll("Worldwide"));
        host.Press("Prefer Engineer at Co1");
        host.Press("Inspect Engineer at Co1");
        host.Press("Preparation", Role.Tab);
        host.Press("Back to comparison");
        host.Press("Remove Engineer at Co1");
        Assert.Empty(host.FindAll("USD 10000/year"));
        host.Press("Back to jobs");
        Assert.NotEmpty(host.FindAll("Review Engineer at Co5"));
    }
}
