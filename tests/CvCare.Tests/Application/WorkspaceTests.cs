using CvCare.Application;
using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class WorkspaceTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task What_is_saved_is_there_the_next_time()
    {
        Workspace workspace = Open();
        await workspace.SaveProfileAsync(Sample.Profile, Cancellation);
        JobApplication tracked = await workspace.TrackAsync(
            new JobPosting(Sample.AdvertText), new TailoredJob(Sample.Brief, Sample.Cv), Cancellation);
        await workspace.MoveAsync(tracked.Id, ApplicationStatus.Interviewing, Cancellation);

        Workspace next = Open();
        await next.LoadAsync(Cancellation);

        Assert.Equivalent(Sample.Profile, next.Profile, strict: true);
        JobApplication read = Assert.IsType<JobApplication>(next.History.Find(Assert.Single(next.Applications).Id));
        Assert.Equal(ApplicationStatus.Interviewing, read.Status);
        Assert.Equivalent(Sample.Cv, read.Cv, strict: true);
    }

    [Fact]
    public async Task A_profile_that_cannot_be_read_is_never_overwritten()
    {
        await File.WriteAllTextAsync(_folder.Data.ProfileFile, "{ damaged", Cancellation);
        Workspace workspace = Open();
        await workspace.LoadAsync(Cancellation);

        Assert.NotNull(workspace.ProfileProblem);
        await Assert.ThrowsAsync<StorageException>(() => workspace.SaveProfileAsync(Sample.Profile, Cancellation));
        Assert.Equal("{ damaged", await File.ReadAllTextAsync(_folder.Data.ProfileFile, Cancellation));
    }

    [Fact]
    public async Task One_damaged_application_is_reported_and_hides_no_other()
    {
        await Open().TrackAsync(
            new JobPosting(Sample.AdvertText), new TailoredJob(Sample.Brief, Sample.Cv), Cancellation);
        await File.WriteAllTextAsync(Path.Combine(_folder.Data.ApplicationsFolder, "bad.json"), "?", Cancellation);

        Workspace workspace = Open();
        await workspace.LoadAsync(Cancellation);

        Assert.Single(workspace.Applications);
        Assert.Contains("bad.json", Assert.Single(workspace.ApplicationProblems));
    }

    [Fact]
    public async Task A_deleted_application_is_gone()
    {
        Workspace workspace = Open();
        JobApplication tracked = await workspace.TrackAsync(
            new JobPosting(Sample.AdvertText), new TailoredJob(Sample.Brief, Sample.Cv), Cancellation);

        await workspace.DeleteAsync(tracked.Id, Cancellation);
        await workspace.LoadAsync(Cancellation);

        Assert.Empty(workspace.Applications);
    }

    [Fact]
    public async Task The_chosen_theme_is_there_the_next_time()
    {
        await Open().UpdateAsync(p => p with { Appearance = Appearance.Dark }, Cancellation);

        Workspace next = Open();
        await next.LoadAsync(Cancellation);

        Assert.Equal(Appearance.Dark, next.Preferences.Appearance);
    }

    private Workspace Open() =>
        new(new ProfileStore(_folder.Data), new ApplicationStore(_folder.Data), new PreferencesStore(_folder.Data),
            TimeProvider.System);
}
