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

    /// <summary>The last changed first.</summary>
    public IReadOnlyList<JobApplication> Applications { get; private set; } = [];

    /// <summary>What couldn't be read of the applications, a line each.</summary>
    public IReadOnlyList<string> ApplicationProblems { get; private set; } = [];

    public Preferences Preferences { get; private set; } = new();

    /// <summary>Why the preferences couldn't be read. They can't be saved while this is set, as with the
    /// profile.</summary>
    public string? PreferencesProblem { get; private set; }

    public void Dispose() => _turn.Dispose();

    public async Task LoadAsync(CancellationToken cancellation)
    {
        PreferencesProblem = await ProblemOf(async () => Preferences = await settings.LoadAsync(cancellation));
        ProfileProblem = await ProblemOf(async () => Profile = await profiles.LoadAsync(cancellation));
        string? problem = await ProblemOf(async () =>
        {
            ApplicationList list = await store.ListAsync(cancellation);
            Applications = list.Applications;
            ApplicationProblems = [.. list.Unreadable.Select(path => $"{path} couldn't be read.")];
        });
        if (problem is not null)
        {
            ApplicationProblems = [problem];
        }
    }

    /// <exception cref="StorageException">It couldn't be saved.</exception>
    public async Task SaveProfileAsync(CareerProfile profile, CancellationToken cancellation)
    {
        RefuseWhile(ProfileProblem);
        await profiles.SaveAsync(profile, cancellation);
        Profile = profile;
    }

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

        await store.SaveAsync(application, cancellation);
        Applications = [application, .. Applications];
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
            JobApplication? current = Applications.FirstOrDefault(application => application.Id == id);
            if (current is null || change(current) is var changed && changed == current)
            {
                return;
            }

            changed = changed with { UpdatedAt = time.GetUtcNow() };
            await store.SaveAsync(changed, cancellation);
            Applications = [changed, .. Applications.Where(application => application.Id != id)];
        }, cancellation);

    /// <exception cref="StorageException">It couldn't be deleted.</exception>
    public Task DeleteAsync(JobApplicationId id, CancellationToken cancellation) => InTurnAsync(async () =>
    {
        await store.DeleteAsync(id, cancellation);
        Applications = [.. Applications.Where(application => application.Id != id)];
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
