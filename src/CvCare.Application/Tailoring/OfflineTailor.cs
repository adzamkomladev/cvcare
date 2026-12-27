using CvCare.Application.Ai;
using CvCare.Domain.Common;
using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Tailoring;

/// <summary>Local ranking only. No profile text is rewritten, and lexical overlap is never proof of proficiency.</summary>
public static class OfflineTailor
{
    public static TailoredCv General(CareerProfile profile) => new(
        profile.Contact, profile.Headline,
        string.IsNullOrWhiteSpace(profile.Summary) ? [] : [new CvLine(profile.Summary, LineOrigin.Original, [])],
        [.. profile.Roles.Select(role => new CvRole(role.Id, role.Title, role.Employer, role.Location, role.Period,
            [.. role.Achievements.Select(a => new CvLine(a.Text, LineOrigin.Original, [new Citation(a.Id, a.Text)]))]))],
        profile.Education, profile.Skills, [], [], []) { Sections = profile.Sections };

    public static TailoringResult Tailor(CareerProfile profile, JobPosting posting, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        string[] lines = Sentences(posting.Text);
        if (lines.Length == 0 || !profile.HasEvidence)
        {
            return new AiFailure(AiFailureReason.NothingFound, "Add profile evidence and paste a job description.");
        }

        FactBook book = FactBook.From(profile);
        List<RequirementMatch> matches = [];
        foreach ((int index, string line) in lines.Index())
        {
            cancellation.ThrowIfCancellationRequested();
            if (index == 0 && lines.Length > 1 && IsTitle(line))
            {
                continue;
            }

            string[] words = JobTerms.Keywords(line);
            if (words.Length == 0)
            {
                continue;
            }

            Requirement requirement = new(new RequirementId($"q{matches.Count + 1}"), line, line, words,
                Optional(line) ? Importance.NiceToHave : Importance.MustHave);
            Citation[] evidence = [.. book.All.Where(fact => JobTerms.Overlaps(line, fact.Text)).Select(Citation.Of)];
            Coverage coverage = evidence.Length == 0 ? Coverage.None
                : evidence.Any(c => JobTerms.Contains(c.Text, line)) ? Coverage.Strong : Coverage.Partial;
            matches.Add(new RequirementMatch(requirement, coverage, evidence));
        }

        if (matches.Count == 0)
        {
            return new AiFailure(AiFailureReason.NothingFound, "Paste the requirements from the job advert.");
        }

        Dictionary<FactId, int> scores = [];
        foreach (RequirementMatch match in matches)
        {
            foreach (Citation citation in match.Evidence)
            {
                scores[citation.Id] = scores.GetValueOrDefault(citation.Id)
                    + (match.Requirement.Importance == Importance.MustHave ? 2 : 1);
            }
        }

        TailoredCv cv = General(profile);
        string[] title = lines[0].Split(" at ", 2, StringSplitOptions.TrimEntries);
        JobBrief brief = new(title[0][..Math.Min(100, title[0].Length)], title.ElementAtOrDefault(1) ?? "",
            [.. matches.Select(m => m.Requirement)]);
        return new TailoredJob(brief, cv with
        {
            Matches = matches,
            Skills = [.. cv.Skills.OrderByDescending(s => scores.GetValueOrDefault(s.Id))],
            Roles = [.. cv.Roles.Select(role => role with
            {
                Lines = [.. role.Lines.OrderByDescending(line => scores.GetValueOrDefault(line.Evidence[0].Id))],
            })],
            Sections = [.. cv.Sections.Select(section => section with
            {
                Entries = [.. section.Entries.OrderByDescending(entry => scores.GetValueOrDefault(entry.Id))],
            })],
        });
    }

    public static string[] MissingSkills(CareerProfile profile, string advert)
    {
        HashSet<string> evidence = [with(StringComparer.OrdinalIgnoreCase),
            .. FactBook.From(profile).All.SelectMany(f => JobTerms.Keywords(f.Text))];
        string[] lines = Sentences(advert);
        return [.. lines.Where((line, i) => i != 0 || lines.Length == 1 || !IsTitle(line))
            .SelectMany(JobTerms.Keywords).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(word => word.Length is > 1 and <= 56 && !evidence.Contains(word))
            .OrderByDescending(word => word.Any(char.IsUpper) || word.Contains('#') || word.Contains('+')).Take(32)];
    }

    private static bool IsTitle(string line) =>
        line.Length <= 80 && line.Contains(" at ", StringComparison.OrdinalIgnoreCase);

    private static string[] Sentences(string text) =>
        [.. text.ReplaceLineEndings("\n").Split(["\n", ". ", "•", "; "],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(100)];

    private static bool Optional(string text) => text.Contains("preferred", StringComparison.OrdinalIgnoreCase)
        || text.Contains("nice to have", StringComparison.OrdinalIgnoreCase)
        || text.Contains("a plus", StringComparison.OrdinalIgnoreCase)
        || text.Contains("optional", StringComparison.OrdinalIgnoreCase);
}
