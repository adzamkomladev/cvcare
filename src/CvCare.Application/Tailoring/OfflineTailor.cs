using CvCare.Application.Ai;
using CvCare.Domain.Common;
using CvCare.Domain.Evidence;
using CvCare.Domain.Grounding;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Tailoring;

/// <summary>Local ranking only. No profile text is rewritten, and lexical overlap is never proof of proficiency.</summary>
public static class OfflineTailor
{
    /// <summary>The whole profile as a CV for no job in particular.</summary>
    public static TailoredCv General(CareerProfile profile) => new(
        profile.Contact, profile.Headline, CvLine.OfSummary(profile.Summary),
        [.. profile.Roles.Select(role => CvRole.Of(role, role.Achievements.Select(CvLine.Of)))],
        profile.Education, profile.Skills, [], [], [])
    { Sections = profile.Sections };

    public static TailoringResult Tailor(CareerProfile profile, JobPosting posting, CancellationToken cancellation)
    {
        string[] lines = Sentences(posting.Text);
        if (lines.Length == 0 || !profile.HasEvidence)
        {
            return new AiFailure(AiFailureReason.NothingFound, "Add profile evidence and paste a job description.");
        }

        List<RequirementMatch> matches = Match(FactBook.From(profile), WithoutTitle(lines), cancellation);
        if (matches.Count == 0)
        {
            return new AiFailure(AiFailureReason.NothingFound, "Paste the requirements from the job advert.");
        }

        string[] title = lines[0].Split(" at ", 2, StringSplitOptions.TrimEntries);
        JobBrief brief = new(title[0][..Math.Min(100, title[0].Length)], title.ElementAtOrDefault(1) ?? "",
            [.. matches.Select(match => match.Requirement)]);
        return new TailoredJob(brief, Rank(General(profile), matches));
    }

    public static string[] MissingSkills(CareerProfile profile, string advert)
    {
        HashSet<string> evidence = [with(StringComparer.OrdinalIgnoreCase),
            .. FactBook.From(profile).All.SelectMany(f => JobTerms.Keywords(f.Text))];
        return [.. WithoutTitle(Sentences(advert))
            .SelectMany(JobTerms.Keywords).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(word => word.Length is > 1 and <= 56 && !evidence.Contains(word))
            .OrderByDescending(word => word.Any(char.IsUpper) || word.Contains('#') || word.Contains('+')).Take(32)];
    }

    private static List<RequirementMatch> Match(FactBook book, IEnumerable<string> lines, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        EvidenceIndex index = new(book);
        List<RequirementMatch> matches = [];
        foreach (string line in lines)
        {
            cancellation.ThrowIfCancellationRequested();
            string[] words = JobTerms.Keywords(line);
            if (words.Length == 0)
            {
                continue;
            }

            Requirement requirement = new(new RequirementId($"q{matches.Count + 1}"), line, line, words,
                Optional(line) ? Importance.NiceToHave : Importance.MustHave);
            Citation[] evidence = [.. index.Find(words).Where(cited => !Denial.In(cited.Text))];
            Coverage coverage = evidence.Length == 0 ? Coverage.None
                : evidence.Any(cited => JobTerms.Contains(cited.Text, line)) ? Coverage.Strong : Coverage.Partial;
            matches.Add(new RequirementMatch(requirement, coverage, evidence));
        }

        return matches;
    }

    // Puts what answers the most of the advert first. Nothing is added and nothing is lost.
    private static TailoredCv Rank(TailoredCv cv, List<RequirementMatch> matches)
    {
        Dictionary<FactId, int> scores = matches
            .SelectMany(match => match.Evidence.Select(cited =>
                (cited.Id, Weight: match.Requirement.Importance is Importance.MustHave ? 2 : 1)))
            .GroupBy(cited => cited.Id)
            .ToDictionary(cited => cited.Key, cited => cited.Sum(each => each.Weight));
        return cv with
        {
            Matches = matches,
            Estimated = true,
            Skills = [.. cv.Skills.OrderByDescending(skill => Score(skill.Id))],
            Roles = [.. cv.Roles.Select(role => role with
            {
                Lines = [.. role.Lines.OrderByDescending(line => Score(line.Evidence[0].Id))],
            })],
            Sections = [.. cv.Sections.Select(section => section with
            {
                Entries = [.. section.Entries.OrderByDescending(entry => Score(entry.Id))],
            })],
        };

        int Score(FactId id) => scores.GetValueOrDefault(id);
    }

    // "Engineer at Acme" on top names the job; it asks for nothing.
    private static IEnumerable<string> WithoutTitle(string[] lines) =>
        lines.Length > 1 && IsTitle(lines[0]) ? lines.Skip(1) : lines;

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
