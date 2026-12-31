using System.Globalization;
using System.Text.RegularExpressions;
using CvCare.Domain.Grounding;

namespace CvCare.Domain.Jobs;

/// <summary>Local clues for sorting and comparison. No candidate facts or deadlines are inferred.</summary>
public sealed partial record JobSignals(string[] TermsFound, string[] PossibleSkills, DateOnly? Deadline, bool Reviewed)
{
    private static readonly HashSet<string> Noise =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "job", "jobs", "role", "apply", "hybrid", "remote", "onsite", "plus", "UK", "US", "USA",
        "closing", "date", "closes", "deadline", "applications", "position", "vacancy", "company", "employer",
        "salary", "full", "part", "time", "week", "about", "days", "hours", "per", "benefits", "join", "based",
    ];

    public static JobSignals Read(Opportunity job, string? page = null)
    {
        string text = !string.IsNullOrWhiteSpace(page) ? page : job.Check?.Latest is { } read
            ? string.Join('\n', read.Requirements) : job.Excerpt;
        string role = job.Title.Split(" at ", 2)[0];
        string[] terms = [.. JobTerms.Keywords($"{role}\n{text}").Where(Relevant).Take(100)];
        HashSet<string> named = new(Terms.Named(text), StringComparer.OrdinalIgnoreCase);
        string[] skills = [.. terms.Where(t => (named.Contains(t) || text.Contains(t + " required", StringComparison.OrdinalIgnoreCase)
            || text.Contains(t + " is a plus", StringComparison.OrdinalIgnoreCase))
            && !text.Contains("in " + t, StringComparison.Ordinal)
            && !text.Contains("at " + t, StringComparison.Ordinal)
            && !DateTimeFormatInfo.InvariantInfo.MonthNames.Contains(t, StringComparer.OrdinalIgnoreCase)).Take(32)];
        return new JobSignals(terms, skills, string.IsNullOrWhiteSpace(page) ? job.Deadline : ClosingDate(text), !string.IsNullOrWhiteSpace(page));
    }

    private static bool Relevant(string term) => (term.Length is > 1 and <= 48 || term == "C") && !Noise.Contains(term);

    public static string DeadlineQuote(string text) => DeadlinePattern().Match(text).Value;

    public static DateOnly? ClosingDate(string text)
    {
        DateOnly? found = null;
        foreach (Match match in DeadlinePattern().Matches(text))
        {
            string date = string.Join(' ', match.Groups[1].Value.Replace(",", "", StringComparison.Ordinal)
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (!DateOnly.TryParseExact(date, ["yyyy-MM-dd", "d MMMM yyyy", "d MMM yyyy", "MMMM d yyyy", "MMM d yyyy"],
                CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsed) || found is not null && found != parsed)
            {
                return null;
            }

            found = parsed;
        }

        return found;
    }

    [GeneratedRegex(@"\b(?:closing date|applications? close[sd]?|apply by|closes|(?:application )?deadline)\b\s*(?:is|on|:|[-–])?\s*(\d{4}-\d{2}-\d{2}|\d{1,2}\s+[a-z]{3,9}\s+\d{4}|[a-z]{3,9}\s+\d{1,2},?\s+\d{4})\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DeadlinePattern();
}
