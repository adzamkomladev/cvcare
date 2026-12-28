using CvCare.Application;
using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class HistoryTests
{
    [Fact]
    public async Task The_profile_opens_while_history_is_pending_and_new_entries_survive()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        using TemporaryFolder folder = new();
        ProfileStore profile = new(folder.Data);
        await profile.SaveAsync(Sample.Profile, token);
        PendingStore store = new();
        using Workspace workspace = new(profile, store, new PreferencesStore(folder.Data), TimeProvider.System);
        bool ready = false;
        Task loading = workspace.LoadAsync(token, () => ready = true);
        await store.Started.Task.WaitAsync(token);
        Assert.True(ready && workspace.HistoryLoading);
        Assert.Equal(Sample.Profile.Contact, workspace.Profile.Contact);
        JobPosting posting = new(Sample.AdvertText);
        var saving = workspace.TrackAsync(posting, new TailoredJob(Sample.Brief, Sample.Cv), token);
        JobApplication old = JobApplication.Start(posting, Sample.Brief, Sample.Cv, DateTimeOffset.UnixEpoch);
        store.Result.SetResult(new ApplicationList([old], ["bad.json"]));
        await loading;
        Assert.Equal([(await saving).Id, old.Id], workspace.Applications.Select(item => item.Id));
        Assert.False(workspace.HistoryLoading);
        Assert.Single(workspace.ApplicationProblems);
    }

    private sealed class PendingStore : IApplicationStore
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<ApplicationList> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<ApplicationList> ListAsync(CancellationToken cancellation, bool summariesOnly = false)
        {
            Started.SetResult();
            return Result.Task;
        }

        public Task SaveAsync(JobApplication application, CancellationToken cancellation) => Task.CompletedTask;
        public Task<JobApplication?> GetAsync(JobApplicationId id, CancellationToken cancellation) =>
            throw new NotSupportedException();
        public Task DeleteAsync(JobApplicationId id, CancellationToken cancellation) => Task.CompletedTask;
    }
}
