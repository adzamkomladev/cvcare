using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;

namespace CvCare.Application;

/// <summary>Keep search and navigation cheap. Only a full, validated record can be opened, edited or backed up.</summary>
public sealed class ApplicationHistory
{
    private readonly Dictionary<JobApplicationId, JobApplication> _opened = [];
    private readonly IApplicationStore _store;

    internal ApplicationHistory(IApplicationStore store) => _store = store;

    public IReadOnlyList<ApplicationSummary> Items { get; private set; } = [];
    public IReadOnlyList<string> Problems { get; private set; } = [];
    public JobApplication? Find(JobApplicationId? id) => id is { } key ? _opened.GetValueOrDefault(key) : null;

    private IReadOnlyList<ApplicationSummary>? _indexed;
    private ILookup<string, ApplicationSummary>? _links;

    public IEnumerable<ApplicationSummary> ForVacancy(string identity)
    {
        if (_indexed != Items)
        {
            _links = Items.Where(a => a.Vacancy is { Length: > 0 }).ToLookup(a => a.Vacancy!, StringComparer.Ordinal);
            _indexed = Items;
        }

        return _links![identity];
    }

    public bool Linked(string identity) => ForVacancy(identity).Any();

    internal async Task LoadAsync(CancellationToken cancellation)
    {
        try
        {
            ApplicationList list = await Task.Run(() => _store.ListAsync(cancellation, summariesOnly: true), cancellation);
            _opened.Clear();
            foreach (JobApplication job in list.Applications)
            {
                _opened.Add(job.Id, job);
            }

            Items = [.. list.Summaries.Concat(list.Applications.Select(ApplicationSummary.From)).OrderByDescending(s => s.UpdatedAt)];
            Problems = [.. list.Unreadable.Select(path => $"{path} couldn't be read.")];
        }
        catch (StorageException problem)
        {
            Problems = [problem.Message];
        }
    }

    internal async Task<JobApplication?> OpenAsync(JobApplicationId id, CancellationToken cancellation)
    {
        if (Find(id) is { } loaded)
        {
            return loaded;
        }

        if (!Items.Any(item => item.Id == id))
        {
            return null;
        }

        JobApplication job = await _store.GetAsync(id, cancellation)
            ?? throw new StorageException("This application is no longer available.");
        _opened.Add(id, job);
        return job;
    }

    // Pre-V5 protected listings have no outcome. Retain only the projection, even across cancellation.
    internal async Task ReadOutcomesAsync(Action<int> progress, CancellationToken cancellation)
    {
        var updated = Items.ToArray();
        int done = 0;
        try
        {
            foreach ((int index, var row) in updated.Index())
            {
                if (row.Outcome is not null || row.Status == ApplicationStatus.Draft)
                {
                    continue;
                }

                cancellation.ThrowIfCancellationRequested();
                try
                {
                    if ((Find(row.Id) ?? await _store.GetAsync(row.Id, cancellation)) is { } job
                        && (ApplicationSummary.From(job) with { Outcome = null }) == row)
                    {
                        updated[index] = row with { Outcome = Outcome.From(job) };
                    }
                }
                catch (StorageException)
                {
                    // Leave the entry explicitly uncounted and available for retry.
                }

                progress(++done);
            }
        }
        finally
        {
            Items = updated;
        }
    }

    internal void Remember(JobApplication job)
    {
        _opened[job.Id] = job;
        Items = [ApplicationSummary.From(job), .. Items.Where(item => item.Id != job.Id)];
    }

    internal void Forget(JobApplicationId id)
    {
        _opened.Remove(id);
        Items = [.. Items.Where(item => item.Id != id)];
    }

    internal async Task<IReadOnlyList<JobApplication>> SnapshotAsync(CancellationToken cancellation)
    {
        ApplicationList all = await Task.Run(() => _store.ListAsync(cancellation), cancellation);
        if (all.Unreadable.Count > 0 || !all.Applications.Select(a => a.Id).ToHashSet().SetEquals(Items.Select(i => i.Id)))
        {
            throw new StorageException("The application files changed. Reopen CV Care before making a backup.");
        }

        return all.Applications;
    }
}
