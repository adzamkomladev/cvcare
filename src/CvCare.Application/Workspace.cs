using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;

namespace CvCare.Application;

/// <summary>What the user is working with: their profile and applications, in memory and in step with what is saved.
/// Memory changes only once a save has succeeded. Used from one thread.</summary>
public sealed class Workspace(IProfileStore profiles, IApplicationStore store, TimeProvider time,
    IPreferencesStore? settings = null) : IDisposable
{
    private readonly SemaphoreSlim _writes = new(1, 1);

    public void Dispose() => _writes.Dispose();

    public Preferences Preferences { get; private set; } = new();
    public string? PreferencesProblem { get; private set; }

    public async Task UpdateAsync(Func<Preferences, Preferences> change, CancellationToken cancellation)
    {
        if (PreferencesProblem is { } problem)
        {
            throw new StorageException(problem);
        }

        await _writes.WaitAsync(cancellation);
        try
        {
            Preferences next = change(Preferences);
            if (settings is not null)
            {
                await settings.SaveAsync(next, cancellation);
            }

            Preferences = next;
        }
        finally
        {
            _writes.Release();
        }
    }

    public CareerProfile Profile { get; private set; } = CareerProfile.Empty;

    /// <summary>Why the profile couldn't be read. While this is set the profile can't be saved either, because that
    /// would replace the file that couldn't be read.</summary>
    public string? ProfileProblem { get; private set; }

    /// <summary>The last changed first.</summary>
    public IReadOnlyList<JobApplication> Applications { get; private set; } = [];

    /// <summary>What couldn't be read of the applications, a line each.</summary>
    public IReadOnlyList<string> ApplicationProblems { get; private set; } = [];

    public async Task LoadAsync(CancellationToken cancellation)
    {
        if (settings is not null)
        {
            try
            {
                Preferences = await settings.LoadAsync(cancellation);
                PreferencesProblem = null;
            }
            catch (StorageException problem)
            {
                PreferencesProblem = problem.Message;
            }
        }

        try
        {
            Profile = await profiles.LoadAsync(cancellation);
            ProfileProblem = null;
        }
        catch (StorageException problem)
        {
            ProfileProblem = problem.Message;
        }

        try
        {
            ApplicationList list = await store.ListAsync(cancellation);
            Applications = list.Applications;
            ApplicationProblems = [.. list.Unreadable.Select(path => $"{path} couldn't be read.")];
        }
        catch (StorageException problem)
        {
            ApplicationProblems = [problem.Message];
        }
    }

    /// <exception cref="StorageException">It couldn't be saved.</exception>
    public async Task SaveProfileAsync(CareerProfile profile, CancellationToken cancellation)
    {
        if (ProfileProblem is { } problem)
        {
            throw new StorageException(problem);
        }

        await profiles.SaveAsync(profile, cancellation);
        Profile = profile;
    }

    /// <summary>Starts tracking an application for a job a CV was made for.</summary>
    /// <exception cref="StorageException">It couldn't be saved.</exception>
    public async Task<JobApplication> TrackAsync(JobPosting posting, TailoredJob job, CancellationToken cancellation)
    {
        JobApplication application = JobApplication.Start(posting, job.Brief, job.Cv, time.GetUtcNow());
        await store.SaveAsync(application, cancellation);
        Applications = [application, .. Applications];
        return application;
    }

    /// <exception cref="StorageException">It couldn't be saved.</exception>
    public Task MoveAsync(JobApplicationId id, ApplicationStatus status, CancellationToken cancellation) =>
        ChangeAsync(id, current => current.Status == status ? current : current.MoveTo(status, time.GetUtcNow()), cancellation);

    public async Task ChangeAsync(JobApplicationId id, Func<JobApplication, JobApplication> change,
        CancellationToken cancellation)
    {
        await _writes.WaitAsync(cancellation);
        try
        {
            if (Applications.FirstOrDefault(application => application.Id == id) is not { } current
                || change(current) is not { } edited || edited == current)
            {
                return;
            }

            JobApplication moved = edited with { UpdatedAt = time.GetUtcNow() };
            await store.SaveAsync(moved, cancellation);
            Applications = [moved, .. Applications.Where(application => application.Id != id)];
        }
        finally
        {
            _writes.Release();
        }
    }

    /// <exception cref="StorageException">It couldn't be deleted.</exception>
    public async Task DeleteAsync(JobApplicationId id, CancellationToken cancellation)
    {
        await _writes.WaitAsync(cancellation);
        try
        {
            await store.DeleteAsync(id, cancellation);
            Applications = [.. Applications.Where(application => application.Id != id)];
        }
        finally
        {
            _writes.Release();
        }
    }
}
