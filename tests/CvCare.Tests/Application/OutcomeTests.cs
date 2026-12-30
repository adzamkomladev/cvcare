using CvCare.Application;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class OutcomeTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);
    private static readonly Guid Plan = Guid.NewGuid();

    private static JobApplication Job(int days = 1, string name = "Search", bool manual = false)
    {
        var now = DateTimeOffset.UnixEpoch;
        SearchOrigin origin = new(manual ? null : Plan, name, "Profile", null, now);
        var posting = new JobPosting("Advert") { Source = new("https://example.org/jobs", origin) };
        return JobApplication.Start(posting, Sample.Brief, Sample.Cv, now).MoveTo(ApplicationStatus.Applied, now)
            with { AppliedOn = Today.AddDays(-days) };
    }

    private static OutcomeEntry Entry(JobApplication job) => ApplicationSummary.From(job).Entry!;

    [Fact]
    public void Count_each_application_once_and_retain_milestones_after_rejection()
    {
        var now = DateTimeOffset.UnixEpoch;
        var job = Job().MoveTo(ApplicationStatus.Interviewing, now).MoveTo(ApplicationStatus.Applied, now)
            .MoveTo(ApplicationStatus.Interviewing, now).MoveTo(ApplicationStatus.Offer, now)
            .MoveTo(ApplicationStatus.Rejected, now);
        var reminder = Job(89, "Old name") with { Next = new(ReminderKind.Interview, Today) };
        OutcomeReport report = OutcomeReport.Build([Entry(job), Entry(job), Entry(reminder), Entry(Job(90)),
            Entry(Job(-1)), Entry(Job() with { Status = ApplicationStatus.Draft }), Entry(Job() with { AppliedOn = null })],
            Today, names: new Dictionary<Guid, string> { [Plan] = "Renamed" });
        var row = Assert.Single(report.Groups);
        Assert.Equal("Renamed", row.Name);
        Assert.Equal(2, row.Jobs.Count);
        Assert.Equal(1, row.Interviewed);
        Assert.Equal(1, row.Offers);
        Assert.Equal(1, row.StillApplied);
        Assert.Single(report.Undated);
        Assert.False(row.Jobs[0].Record.Partial);
    }

    [Fact]
    public void One_off_unknown_and_deleted_sources_remain_distinct_and_filters_combine()
    {
        OutcomeEntry[] jobs = [Entry(Job(manual: true)), Entry(Job() with { Posting = new("Unknown") }),
            Entry(Job(95, "Deleted") with { Changes = [], Status = ApplicationStatus.Offer })];
        var report = OutcomeReport.Build(jobs, Today, days: 0);
        Assert.Equal(3, report.Groups.Count);
        Assert.Equal(1, report.Total.Offers);
        Assert.Equal(1, report.Incomplete);
        Assert.Equal(new VersionCount(null, 3, 0, 1), Assert.Single(report.Versions));
        var filtered = OutcomeReport.Build(jobs, Today, 365, "glob", "del", ApplicationStatus.Offer);
        Assert.True(Assert.Single(filtered.Total.Jobs).Record.Partial);
        Assert.Equal(Plan, Assert.Single(filtered.Groups).PlanId);
    }

    [Fact]
    public async Task Read_legacy_summaries_only_on_request_without_writes_or_keeping_cvs()
    {
        using TemporaryFolder folder = new();
        var token = TestContext.Current.CancellationToken;
        Legacy store = new(Job());
        using Workspace workspace = new(new ProfileStore(folder.Data), store,
            new PreferencesStore(folder.Data), TimeProvider.System);
        await workspace.LoadAsync(token);
        Assert.Equal(0, store.Reads);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => workspace.ReadOutcomesAsync(_ => { }, new(true)));
        int progress = 0;
        await workspace.ReadOutcomesAsync(count => progress = count, token);
        Assert.Equal(2, progress);
        Assert.Equal(2, store.Reads);
        Assert.Null(workspace.History.Find(store.Saved.Id));
        Assert.Single(workspace.Applications, j => j.Entry is not null);
        Assert.Single(workspace.Applications, j => j.Entry is null);
        await workspace.ReadOutcomesAsync(_ => { }, token);
        Assert.Equal(3, store.Reads);
    }

    private sealed class Legacy(JobApplication saved) : IApplicationStore
    {
        public JobApplication Saved => saved;
        public int Reads { get; private set; }
        public Task<ApplicationList> ListAsync(CancellationToken cancellation, bool summariesOnly = false)
        {
            var old = ApplicationSummary.From(saved) with { Outcome = null };
            return Task.FromResult(new ApplicationList([], []) { Summaries = [old, old with { Id = JobApplicationId.New() }] });
        }

        public Task<JobApplication?> GetAsync(JobApplicationId id, CancellationToken cancellation)
        {
            Reads++;
            return id == saved.Id ? Task.FromResult<JobApplication?>(saved) : throw new StorageException("Unreadable");
        }

        public Task SaveAsync(JobApplication application, CancellationToken cancellation) => throw new NotSupportedException();
        public Task DeleteAsync(JobApplicationId id, CancellationToken cancellation) => throw new NotSupportedException();
    }
}
