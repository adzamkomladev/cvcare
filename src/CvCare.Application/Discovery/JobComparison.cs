using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Discovery;

public enum JobOrder { Recommended, BestMatch, ClosingSoon, Original, BestForMe }

public sealed record JobComparison(Opportunity Job, JobSignals Signals, string[] Shared, string[] Missing, string? Downranked)
{
    public static HashSet<string> ProfileTerms(FactBook book) => Words(ProfileLines(book));
    public static IEnumerable<string> ProfileLines(FactBook book) => book.All.Select(f => f switch
    {
        RoleFact role => role.Role.Title,
        EducationFact school => school.Education.Qualification,
        _ => f.Text,
    });

    public string[] Compare(CvDocument document) => Compare(DocumentTerms(document));

    public static HashSet<string> DocumentTerms(CvDocument document) => Words(DocumentLines(document));
    public static IEnumerable<string> DocumentLines(CvDocument document) => document.Header.Concat(
        document.Sections.Where(s => s.Visible).SelectMany(s => s.Items).Where(i => i.Visible).SelectMany(i => i.Lines))
        .Where(p => p.Printed && p.Kind is not (Ink.Name or Ink.Contact or Ink.Detail or Ink.Heading)).Select(p => p.Text);

    private string[] Compare(HashSet<string> words) => [.. Signals.TermsFound.Where(words.Contains)];

    private static HashSet<string> Words(IEnumerable<string> lines) =>
        new(lines.SelectMany(JobTerms.Keywords), StringComparer.OrdinalIgnoreCase);

    public static JobComparison Assess(Opportunity job, JobSignals signals, HashSet<string> evidence,
        IReadOnlyList<string> deprioritised) => new(job, signals,
        [.. signals.TermsFound.Where(evidence.Contains)], [.. signals.PossibleSkills.Where(word => !evidence.Contains(word))],
        deprioritised.FirstOrDefault(word => JobTerms.Contains(job.Title, word) || JobTerms.Contains(job.Excerpt, word)));

    public static IEnumerable<JobComparison> Sort(IEnumerable<JobComparison> jobs, JobOrder order, DateOnly today)
    {
        if (order == JobOrder.Original)
        {
            return jobs;
        }

        var open = jobs.OrderBy(j => j.Signals.Deadline < today);
        return order switch
        {
            JobOrder.BestMatch => open.ThenByDescending(j => j.Shared.Length),
            JobOrder.ClosingSoon => open.ThenBy(j => j.Signals.Deadline ?? DateOnly.MaxValue),
            _ => open.ThenBy(j => j.Downranked is not null)
                .ThenByDescending(j => j.Shared.Length > 0)
                .ThenByDescending(j => j.Signals.Deadline is { } due && due.DayNumber - today.DayNumber is >= 0 and <= 7)
                .ThenByDescending(j => j.Shared.Length)
                .ThenBy(j => j.Signals.Deadline ?? DateOnly.MaxValue),
        };
    }

    public static IEnumerable<(string Term, int Count)> Gaps(IEnumerable<JobComparison> jobs) =>
        jobs.DistinctBy(j => j.Job.Group?.ToString() ?? j.Job.Identity).SelectMany(j => j.Missing.Distinct(StringComparer.OrdinalIgnoreCase))
            .GroupBy(t => t, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() >= 2)
            .Select(g => (Term: g.Key, Count: g.Count())).OrderByDescending(g => g.Count)
            .ThenBy(g => g.Term, StringComparer.OrdinalIgnoreCase).Take(10);
}
