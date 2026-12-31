using CvCare.Application.Ports;
using CvCare.Domain.Jobs;

namespace CvCare.Application.Discovery;

/// <summary>One user-approved pass. Commit each completed read independently and never revive a removed link.</summary>
public sealed class AdvertBatch(Workspace workspace, IAdvertReader reader)
{
    public const int Limit = 5;

    public static Opportunity Record(Opportunity job, ReadResult result, DateTimeOffset now) => result switch
    {
        SourceText source => AdvertCheck.Observe(job, source.Text, now, metadata: source.Metadata),
        ReadFailure failure => AdvertCheck.Failed(job, now, failure.Reason),
    };

    public async Task RunAsync(IReadOnlyList<Opportunity> selection, Action<int> progress, CancellationToken token)
    {
        if (selection.Count is 0 or > Limit || selection.Any(j => j.Archived || !j.Usable)
            || selection.DistinctBy(j => j.Identity).Count() != selection.Count)
        {
            return;
        }

        int done = 0;
        foreach (var job in selection)
        {
            token.ThrowIfCancellationRequested();
            if (!workspace.Preferences.SavedJobs.Any(j => ReferenceEquals(job, j)))
            {
                continue;
            }

            var result = await reader.FetchAsync(job.Url, token);
            token.ThrowIfCancellationRequested();
            var updated = Record(job, result, workspace.LocalNow);
            await workspace.UpdateAsync(p => p with
            {
                SavedJobs = [.. p.SavedJobs.Select(j => ReferenceEquals(job, j) ? updated : j)],
            }, token);
            progress(++done);
        }
    }
}
