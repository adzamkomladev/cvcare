using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class ResultsTests
{
    [Fact]
    public async Task Inspect_records_and_review_the_saved_plan_without_enabling_running_or_changing_it()
    {
        using TemporaryFolder folder = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        var token = TestContext.Current.CancellationToken;
        var now = DateTimeOffset.Now;
        var plan = new SearchPlan(Guid.NewGuid(), "New name",
            new("Leeds jobs", "Backend", CvSource.Profile, null, Provider.Claude, "claude-test", ""), 4, 2)
            { Paused = true };
        var settings = new PreferencesStore(folder.Data);
        await settings.SaveAsync(new Preferences { Discovery = new DiscoveryState { Plans = [plan] } }, token);
        var job = JobApplication.Start(new(Sample.AdvertText)
        {
            Source = new("https://jobs.example.org/one", new(plan.Id, "Original", "Profile", null, now)),
        }, Sample.Brief, Sample.Cv, now).MoveTo(ApplicationStatus.Applied, now)
            .MoveTo(ApplicationStatus.Interviewing, now).MoveTo(ApplicationStatus.Rejected, now);
        await new ApplicationStore(folder.Data).SaveAsync(job, token);
        using HeadlessHost host = folder.Open(fonts);
        host.Press("Applications", Role.Tab);
        host.Press("Outcomes");
        Assert.Empty(host.Check());
        host.Press("Inspect New name");
        Assert.NotEmpty(host.FindAll("Interviewed"));
        host.Press("Open Platform engineer");
        Assert.NotEmpty(host.FindAll("Edit and export"));
        host.Press("Back");
        host.Press("Review search");
        Assert.NotEmpty(host.FindAll("Search name"));
        var saved = await settings.LoadAsync(token);
        Assert.Equal(plan, Assert.Single(saved.Discovery.Plans));
        Assert.Empty(saved.Discovery.History);
    }
}
