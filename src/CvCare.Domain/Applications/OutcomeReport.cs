using CvCare.Domain.Common;

namespace CvCare.Domain.Applications;

/// <summary>A small historical projection. A reminder or scheduled interview is never a milestone.</summary>
public sealed record Outcome(DateOnly? AppliedOn, Guid? PlanId, string? Search, SentVersion? Sent,
    bool Interviewed, bool Offer, bool Partial)
{
    public bool Valid => PlanId != Guid.Empty && (PlanId is null || Search is not null)
        && (Search is null || !string.IsNullOrWhiteSpace(Search) && Search.Length <= 64 && !Search.Any(char.IsControl))
        && (Sent is null || Enum.IsDefined(Sent.Value));

    public static Outcome From(JobApplication job)
    {
        var origin = job.Posting.Source?.Origin;
        bool Reached(ApplicationStatus status) => job.Status == status || job.Changes.Any(c => c.Status == status);
        return new(job.AppliedOn, origin?.PlanId, origin?.Search, job.Sent?.Version,
            Reached(ApplicationStatus.Interviewing), Reached(ApplicationStatus.Offer),
            job.Changes.Count == 0 || job.Changes[0].Status != ApplicationStatus.Draft
            || job.Changes[0].At != job.CreatedAt);
    }
}

public sealed record OutcomeEntry(JobApplicationId Id, string Title, string Company, ApplicationStatus Status,
    Outcome Record);

public sealed record OutcomeGroup(Guid? PlanId, string Name, IReadOnlyList<OutcomeEntry> Jobs)
{
    public int Interviewed { get; } = Jobs.Count(j => j.Record.Interviewed);
    public int Offers { get; } = Jobs.Count(j => j.Record.Offer);
    public int StillApplied { get; } = Jobs.Count(j => j.Status == ApplicationStatus.Applied);
}

public sealed record VersionCount(SentVersion? Sent, int Applied, int Interviews, int Offers);

public sealed record OutcomeReport(OutcomeGroup Total, IReadOnlyList<OutcomeGroup> Groups,
    IReadOnlyList<OutcomeEntry> Undated)
{
    public int Incomplete { get; } = Total.Jobs.Count(j => j.Record.Partial);
    public IReadOnlyList<VersionCount> Versions { get; } = [.. Total.Jobs.GroupBy(j => j.Record.Sent)
        .Select(g => new VersionCount(g.Key, g.Count(), g.Count(j => j.Record.Interviewed), g.Count(j => j.Record.Offer)))];

    public static OutcomeReport Build(IEnumerable<OutcomeEntry> jobs, DateOnly today, int days = 90,
        string employer = "", string search = "", ApplicationStatus? status = null,
        IReadOnlyDictionary<Guid, string>? names = null)
    {
        string Name(Outcome entry) => entry.PlanId is { } id ? names?.GetValueOrDefault(id) ?? entry.Search!
            : entry.Search is null ? "Unknown source" : "One-off searches";

        var candidates = jobs.Where(j => j.Status != ApplicationStatus.Draft && (status is null || j.Status == status)
                && j.Company.Contains(employer.Trim(), StringComparison.OrdinalIgnoreCase))
            .DistinctBy(j => j.Id).OrderByDescending(j => j.Record.AppliedOn);
        List<OutcomeGroup> rows = [];
        List<OutcomeEntry> dated = [];
        List<OutcomeEntry> undated = [];
        foreach (var group in candidates.GroupBy(j => (j.Record.PlanId, Known: j.Record.Search is not null)))
        {
            string title = Name(group.First().Record);
            if (!title.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            List<OutcomeEntry> period = [];
            foreach (var job in group)
            {
                if (job.Record.AppliedOn is not { } date)
                {
                    undated.Add(job);
                }
                else if (date <= today && (days == 0 || today.DayNumber - date.DayNumber < days))
                {
                    period.Add(job);
                }
            }

            if (period.Count > 0)
            {
                rows.Add(new(group.Key.PlanId, title, period));
                dated.AddRange(period);
            }
        }

        OutcomeGroup[] groups = [.. rows
            .OrderByDescending(g => g.Jobs.Count).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)];
        return new(new(null, "All searches", dated), groups, undated);
    }
}
