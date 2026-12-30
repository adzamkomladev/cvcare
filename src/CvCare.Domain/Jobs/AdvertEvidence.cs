using System.Text.RegularExpressions;

namespace CvCare.Domain.Jobs;

/// <summary>Conservative extraction. A missing page, a generic result list or a past date cannot prove closure.</summary>
public static partial class AdvertEvidence
{
    public static JobObservation Original(Opportunity job) =>
        Extract(job, job.Excerpt, DateTimeOffset.MinValue, false);

    public static JobObservation? Read(Opportunity job, string text, DateTimeOffset now, bool pasted)
    {
        if (text.Length is 0 or > 60000 || Wall().IsMatch(text))
        {
            return null;
        }

        var read = Extract(job, text, now, pasted);
        var original = Original(job);
        bool title = original.Role.Length >= 3 && text.Contains(original.Role, StringComparison.OrdinalIgnoreCase);
        bool employer = original.Employer.Length > 0 && text.Contains(original.Employer, StringComparison.OrdinalIgnoreCase);
        bool reference = original.Reference.Length > 0 && Equal(original.Reference, read.Reference);
        bool scoped = reference && employer || title && (employer || original.Employer.Length == 0);
        if (Replaced(job.Check?.Latest ?? original, read) && read.Valid)
        {
            return read;
        }
        if (!scoped && (!employer && !title || JobTerms.Keywords(job.Excerpt).Intersect(JobTerms.Keywords(text), StringComparer.OrdinalIgnoreCase).Take(2).Count() < 2))
        {
            return null;
        }

        if (!scoped || !read.Valid)
        {
            return read.Valid ? read with { Closure = "" } : null;
        }

        return read;
    }

    private static JobObservation Extract(Opportunity job, string text, DateTimeOffset now, bool pasted)
    {
        string[] title = job.Title.Split(" at ", 2, StringSplitOptions.TrimEntries);
        string plain = Whitespace().Replace(text, " ").Trim();
        string role = Field(text, "Job title", 240);
        string employer = Field(text, "Employer", 160);
        string location = Field(text, "Location", 160);
        string reference = Reference().Match(plain).Groups[1].Value;
        string[] heading = text.Split('\n', 2)[0].Trim().Split(" at ", 2, StringSplitOptions.TrimEntries);
        if (now != default && heading.Length == 2 && heading[0].Length <= 120 && heading[1].Length <= 120
            && !heading.Any(h => h.Contains(':') || h.EndsWith('.')))
        {
            role = heading[0];
            employer = heading[1];
        }

        var date = Uncertain().IsMatch(plain) ? null : JobSignals.ClosingDate(plain);
        string proof = date is not null ? JobSignals.DeadlineQuote(plain) : "";
        string[] lines = [.. Sentences().Split(text).Select(line => Whitespace().Replace(line, " ").Trim())
            .Where(line => line.Length is > 0 and <= 240 && Requirement().IsMatch(line))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(6)];
        return new(now, pasted, role.Length > 0 ? role : title[0], employer.Length > 0 ? employer : title.ElementAtOrDefault(1) ?? "",
            reference, location, date, proof, Closure().Match(text).Groups[1].Value, lines);
    }

    private static string Field(string text, string name, int limit)
    {
        foreach (var line in text.Split('\n'))
        {
            if (line.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase))
            {
                string value = Whitespace().Replace(line[(name.Length + 1)..], " ").Trim();
                return value.Length <= limit ? value : "";
            }
        }
        return "";
    }

    public static bool Equal(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    public static bool Replaced(JobObservation a, JobObservation b) =>
        Conflict(a.Reference, b.Reference) || Conflict(a.Employer, b.Employer) || Conflict(a.Role, b.Role);

    private static bool Conflict(string a, string b) => a.Length > 0 && b.Length > 0 && !Equal(a, b);

    [GeneratedRegex(@"\b(?:job (?:id|reference|ref)|vacancy (?:id|reference)|requisition (?:id|number)|ref(?:erence)?)\s*[:#-]?\s*((?=[A-Z0-9_-]{0,79}\d)[A-Z0-9][A-Z0-9_-]{1,79})\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Reference();

    [GeneratedRegex(@"(?:^|[.!?]\s+|[\r\n]+)((?:applications for this (?:job|position|role|vacancy) (?:are now closed|have closed)|this (?:position|vacancy|job|role) (?:has been filled|is now closed|is no longer accepting applications)|we are no longer accepting applications for this (?:job|position|role|vacancy)))(?=[.!](?:\s|$)|[\r\n]|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Closure();

    [GeneratedRegex(@"\b(?:sign in to (?:view|continue)|log in to (?:view|continue)|verify you are human|access denied|enable javascript to continue|checking your browser|page not found)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Wall();

    [GeneratedRegex(@"\b(?:must|required|requires?|requirements?|essential|mandatory|preferred|desirable|a plus|nice to have|experience with|proficient in|minimum)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Requirement();

    [GeneratedRegex(@"\b(?:closes|deadline|apply by|applications close|closing date)\b[^.]{0,60}(?:\d:\d\d|\b(?:tomorrow|soon|TBC|midnight|EST|PST|CET|UTC|GMT)\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Uncertain();

    [GeneratedRegex(@"(?<=[.!?])\s+|[\r\n]+")]
    private static partial Regex Sentences();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
