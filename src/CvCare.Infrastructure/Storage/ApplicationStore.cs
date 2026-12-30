using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;

namespace CvCare.Infrastructure.Storage;

/// <summary>Keeps each application in a file of its own, so one can be damaged, copied or deleted without the
/// others.</summary>
public sealed class ApplicationStore(DataFolder folder) : IApplicationStore
{
    public Task<JobApplication?> GetAsync(JobApplicationId id, CancellationToken cancellation) =>
        Open(PathOf(id)).ReadAsync(cancellation);

    public async Task<ApplicationList> ListAsync(CancellationToken cancellation, bool summariesOnly = false)
    {
        List<JobApplication> applications = [];
        List<ApplicationSummary> summaries = [];
        List<string> unreadable = [];
        foreach (string path in Files())
        {
            try
            {
                void Listed(ApplicationSummary summary)
                {
                    if (PathOf(summary.Id) != path || !Enum.IsDefined(summary.Status) || summary.Score is < 0 or > 100
                        || summary.Outcome is { Valid: false }
                        || summary.Next is { } reminder && !Enum.IsDefined(reminder.Kind)
                        || summary.Vacancy is { } link && (link.Length is 0 or > 8192 || link.Any(char.IsControl)))
                    {
                        throw new StorageException("Invalid application summary.");
                    }

                    summaries.Add(summary);
                }

                if (await Open(path).ReadAsync(cancellation, summariesOnly ? Listed : null) is { } application)
                {
                    applications.Add(application);
                }
            }
            catch (StorageException)
            {
                unreadable.Add(path);
            }
        }

        return new ApplicationList([.. applications.OrderByDescending(entry => entry.UpdatedAt)], unreadable) { Summaries = summaries };
    }

    public Task SaveAsync(JobApplication application, CancellationToken cancellation) =>
        Open(PathOf(application.Id)).WriteAsync(application, cancellation);

    public Task DeleteAsync(JobApplicationId id, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        string path = PathOf(id);
        try
        {
            File.Delete(path);
            folder.Documents.Forget(path);
            return Task.CompletedTask;
        }
        catch (DirectoryNotFoundException)
        {
            return Task.CompletedTask;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new StorageException($"{path} couldn't be deleted.", problem);
        }
    }

    private DocumentFile<JobApplication> Open(string path) =>
        new(path, StorageJson.Default.DocumentJobApplication, folder, application => PathOf(application.Id) == path);

    private string[] Files()
    {
        try
        {
            return Directory.Exists(folder.ApplicationsFolder)
                ? Directory.GetFiles(folder.ApplicationsFolder, "*.json")
                : [];
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new StorageException($"{folder.ApplicationsFolder} couldn't be opened.", problem);
        }
    }

    // An id can come from a file someone edited, so it is held to what CvCare makes before it becomes a path.
    private string PathOf(JobApplicationId id) => id.Value.All(char.IsAsciiLetterOrDigit) && id.Value.Length > 0
        ? Path.Combine(folder.ApplicationsFolder, $"{id}.json")
        : throw new StorageException($"\"{id}\" isn't a valid application id.");
}
