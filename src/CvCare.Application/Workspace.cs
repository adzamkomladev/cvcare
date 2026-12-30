using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;

namespace CvCare.Application;

/// <summary>What the user is working with: their profile, applications and preferences, in memory and in step with what
/// is saved. Memory changes only once a save has succeeded. Used from one thread.</summary>
public sealed class Workspace(
    IProfileStore profiles, IApplicationStore store, IPreferencesStore settings, TimeProvider time) : IDisposable
{
    // One change at a time, so that each starts from what the last one saved.
    private readonly SemaphoreSlim _turn = new(1, 1);

    public CareerProfile Profile { get; private set; } = CareerProfile.Empty;

    /// <summary>Why the profile couldn't be read. While this is set the profile can't be saved either, because that
    /// would replace the file that couldn't be read.</summary>
    public string? ProfileProblem { get; private set; }

    public ApplicationHistory History { get; } = new(store);
    public IReadOnlyList<ApplicationSummary> Applications => History.Items;

    /// <summary>What couldn't be read of the applications, a line each.</summary>
    public IReadOnlyList<string> ApplicationProblems => History.Problems;

    public Preferences Preferences { get; private set; } = new();

    /// <summary>Why the preferences couldn't be read. They can't be saved while this is set, as with the
    /// profile.</summary>
    public string? PreferencesProblem { get; private set; }

    public void Dispose() => _turn.Dispose();

    public DateTimeOffset LocalNow => time.GetLocalNow();
    internal DateTimeOffset UtcNow => time.GetUtcNow();
    public bool HistoryLoading { get; private set; }
    public event Action<JobApplicationId>? ApplicationDeleted;

    public async Task LoadAsync(CancellationToken cancellation, Action? ready = null)
    {
        PreferencesProblem = await ProblemOf(async () => Preferences = await settings.LoadAsync(cancellation));
        ProfileProblem = await ProblemOf(async () => Profile = await profiles.LoadAsync(cancellation));
        HistoryLoading = true;
        try
        {
            await InTurnAsync(async () =>
            {
                ready?.Invoke();
                await History.LoadAsync(cancellation);
            }, cancellation);
        }
        finally
        {
            HistoryLoading = false;
        }
    }

    public Task ReadOutcomesAsync(Action<int> progress, CancellationToken cancellation) =>
        InTurnAsync(() => History.ReadOutcomesAsync(progress, cancellation), cancellation);

    public Task OpenAsync(JobApplicationId id, CancellationToken cancellation) =>
        InTurnAsync(() => History.OpenAsync(id, cancellation), cancellation);

    /// <exception cref="StorageException">It couldn't be saved.</exception>
    public Task SaveProfileAsync(CareerProfile profile, CancellationToken cancellation) => InTurnAsync(async () =>
    {
        RefuseWhile(ProfileProblem);
        await profiles.SaveAsync(profile, cancellation);
        Profile = profile;
    }, cancellation);

    public int Unreadable => (ProfileProblem is null ? 0 : 1) + (PreferencesProblem is null ? 0 : 1)
        + ApplicationProblems.Count;

    public Task EncryptAsync(ILocalDocuments documents, CancellationToken cancellation) =>
        InTurnAsync(() => Task.Run(() => documents.EncryptAsync(cancellation), cancellation), cancellation);

    public Task BackupAsync(ILocalDocuments documents, string path, string password, CancellationToken cancellation) =>
        InTurnAsync(async () =>
        {
            if (Unreadable > 0)
            {
                throw new StorageException("Resolve unreadable documents before creating a backup.");
            }

            var snapshot = new BackupContents(Profile, Preferences, await History.SnapshotAsync(cancellation));
            await documents.BackupAsync(snapshot, path, password, cancellation);
        }, cancellation);

    /// <exception cref="StorageException">They couldn't be saved.</exception>
    public Task UpdateAsync(Func<Preferences, Preferences> change, CancellationToken cancellation)
    {
        RefuseWhile(PreferencesProblem);
        return InTurnAsync(async () =>
        {
            Preferences next = change(Preferences);
            await settings.SaveAsync(next, cancellation);
            Preferences = next;
        }, cancellation);
    }

    /// <summary>Starts tracking an application for a job a CV was made for.</summary>
    /// <exception cref="StorageException">It couldn't be saved.</exception>
    public Task<JobApplication> TrackAsync(JobPosting posting, TailoredJob job, CancellationToken cancellation) =>
        TrackAsync(posting, job, null, cancellation);

    public async Task<JobApplication> TrackAsync(
        JobPosting posting, TailoredJob job, Template? layout, CancellationToken cancellation)
    {
        JobApplication application = JobApplication.Start(posting, job.Brief, job.Cv, time.GetUtcNow())
            with
        { Layout = layout };

        await InTurnAsync(async () =>
        {
            await store.SaveAsync(application, cancellation);
            History.Remember(application);
        }, cancellation);
        return application;
    }

    /// <exception cref="StorageException">It couldn't be saved.</exception>
    public Task MoveAsync(JobApplicationId id, ApplicationStatus status, CancellationToken cancellation) => ChangeAsync(
        id, current => current.Status == status ? current : current.MoveTo(status, time.GetUtcNow()), cancellation);

    /// <summary>Changes an application, if it is still there and the change makes a difference.</summary>
    /// <exception cref="StorageException">It couldn't be saved.</exception>
    public Task ChangeAsync(
        JobApplicationId id, Func<JobApplication, JobApplication> change, CancellationToken cancellation) =>
        InTurnAsync(async () =>
        {
            JobApplication? current = await History.OpenAsync(id, cancellation);
            if (current is null || change(current) is var changed && changed == current)
            {
                return;
            }

            changed = changed with { UpdatedAt = time.GetUtcNow() };
            await store.SaveAsync(changed, cancellation);
            History.Remember(changed);
        }, cancellation);

    /// <exception cref="StorageException">It couldn't be deleted.</exception>
    public Task DeleteAsync(JobApplicationId id, CancellationToken cancellation) => InTurnAsync(async () =>
    {
        await store.DeleteAsync(id, cancellation);
        History.Forget(id);
        ApplicationDeleted?.Invoke(id);
    }, cancellation);

    private async Task InTurnAsync(Func<Task> change, CancellationToken cancellation)
    {
        await _turn.WaitAsync(cancellation);
        try
        {
            await change();
        }
        finally
        {
            _turn.Release();
        }
    }

    private static async Task<string?> ProblemOf(Func<Task> load)
    {
        try
        {
            await load();
            return null;
        }
        catch (StorageException problem)
        {
            return problem.Message;
        }
    }

    private static void RefuseWhile(string? problem)
    {
        if (problem is not null)
        {
            throw new StorageException(problem);
        }
    }
}
