using CvCare.Domain.Applications;
using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;

namespace CvCare.Domain.Practice;

public enum PracticeCopy { Sent, Checked, Edited, Advert }
public enum InterviewFocus { Recruiter, Technical, Behavioural }

/// <summary>Historical evidence follows visible, cited wording only. Current facts are for local comparison.</summary>
public sealed record Priority(string Advert, string? Wording, bool Edited, Citation? Original, string? Current)
{
    public static Priority AdvertOnly(string text) => new(text, null, false, null, null);
}

public sealed record InterviewBrief(PracticeCopy Copy, IReadOnlyList<Priority> Priorities)
{
    public static PracticeCopy? Suggested(JobApplication job) => job.Sent switch
    {
        { Copy: not null } => PracticeCopy.Sent,
        null when job.Status == ApplicationStatus.Draft => PracticeCopy.Checked,
        _ => null,
    };

    public static InterviewBrief? Prepare(JobApplication job, PracticeCopy copy, CvDocument checkedCv, CareerProfile profile)
    {
        CvDocument? selected = copy switch
        {
            PracticeCopy.Sent => job.Sent?.Copy,
            PracticeCopy.Checked => checkedCv,
            PracticeCopy.Edited => job.Edition,
            _ => null,
        };
        if (selected is null && copy != PracticeCopy.Advert)
        {
            return null;
        }

        Paragraph[] lines = selected is null ? [] : [.. Visible(selected)];
        FactBook facts = FactBook.From(profile);
        EvidenceIndex index = new(facts);
        List<Priority> priorities = [];
        foreach (Requirement need in job.Brief.Requirements.OrderBy(r => r.Importance)
            .Where(r => !string.IsNullOrWhiteSpace(r.Quote) && job.Posting.Text.Contains(r.Quote, StringComparison.Ordinal))
            .DistinctBy(r => r.Quote).Take(3))
        {
            if (selected is null)
            {
                priorities.Add(Priority.AdvertOnly(need.Quote));
                continue;
            }

            var match = job.Cv.Matches.FirstOrDefault(m => m.Requirement.Id == need.Id && m.Requirement.Quote == need.Quote);
            var keywords = JobTerms.Keywords(need.Quote);
            bool Related(Paragraph line) => line.Source?.Evidence.Any(e =>
                match?.Evidence.Contains(e) == true) == true || JobTerms.Overlaps(need.Quote, line.Text);
            Paragraph? found = lines.FirstOrDefault(line => line.Source?.Evidence.Count > 0 && Related(line))
                ?? lines.FirstOrDefault(Related);
            Citation? source = found?.Source?.Evidence.FirstOrDefault(e => match?.Evidence.Contains(e) == true)
                ?? found?.Source?.Evidence.FirstOrDefault(e => JobTerms.Overlaps(need.Quote, e.Text));
            string? current = source is null ? index.Match(need.Quote, keywords).Evidence.FirstOrDefault()?.Text
                : facts[source.Id]?.Text;
            bool edited = found is { Source: null } && !Visible(checkedCv).Any(p => p.Text == found.Text);
            priorities.Add(new(need.Quote, found?.Text, edited, source, current == source?.Text ? null : current));
        }

        if (priorities.Count == 0 && job.Posting.Text.Trim() is { Length: > 0 } text)
        {
            priorities.Add(Priority.AdvertOnly(Excerpt(text)));
        }

        return new(copy, priorities);
    }

    public static string Excerpt(string text, int limit = 220) => text.Length <= limit ? text
        : text[..(char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit)];

    private static IEnumerable<Paragraph> Visible(CvDocument document) => document.Sections.Where(s => s.Visible)
        .SelectMany(s => s.Items).Where(i => i.Visible).SelectMany(i => i.Lines)
        .Where(p => p.Printed && p.Kind is not (Ink.Contact or Ink.Name));
}
