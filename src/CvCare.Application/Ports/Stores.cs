using CvCare.Domain.Applications;
using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Application.Ports;

public interface IProfileStore
{
    /// <summary>The saved profile, or an empty one before the first save.</summary>
    /// <exception cref="StorageException">There is one, and it can't be read.</exception>
    Task<CareerProfile> LoadAsync(CancellationToken cancellation);

    Task SaveAsync(CareerProfile profile, CancellationToken cancellation);
}

public interface IApplicationStore
{
    Task<ApplicationList> ListAsync(CancellationToken cancellation, bool summariesOnly = false);
    Task<JobApplication?> GetAsync(JobApplicationId id, CancellationToken cancellation);

    Task SaveAsync(JobApplication application, CancellationToken cancellation);

    Task DeleteAsync(JobApplicationId id, CancellationToken cancellation);
}

/// <param name="Applications">Every tracked application that can be read, the last changed first.</param>
/// <param name="Unreadable">The files that can't: shown, so that one damaged file never hides itself or the
/// rest.</param>
public sealed record ApplicationList(IReadOnlyList<JobApplication> Applications, IReadOnlyList<string> Unreadable)
{
    public IReadOnlyList<ApplicationSummary> Summaries { get; init; } = [];
}

/// <summary>Keeps the AI provider's key somewhere safer than a file.</summary>
public interface IApiKeyStore
{
    /// <summary>Whether this system has somewhere to save a key. Without it, a key comes from the
    /// environment.</summary>
    bool CanSave { get; }

    ApiKeySource Source { get; }

    /// <exception cref="StorageException">The system's store refused.</exception>
    string? Read();

    void Save(string key);

    void Delete();
}

public enum ApiKeySource
{
    None,
    Environment,
    Saved,
}

/// <summary>Saved data couldn't be read or written. The message is for the user.</summary>
public sealed class StorageException(string message, Exception? inner = null) : Exception(message, inner);
