using System.Text.RegularExpressions;

namespace CvCare.Domain.Jobs;

public enum DetailSource { Listing, Metadata, Pasted, Confirmed }

public sealed record JobDetail(JobField Field, string Value, string Quote, DetailSource Source)
{
    public bool Valid => Enum.IsDefined(Field) && Enum.IsDefined(Source)
        && Value is { Length: > 0 and <= 240 } && !Value.Any(char.IsControl)
        && Quote is { Length: > 0 and <= 240 } && !Quote.Any(char.IsControl);
}

public sealed record VacancyTerms(JobDetail[] Evidence, JobDetail[] Corrections)
{
    public bool ReviewedRequirements { get; init; }
    public string[] Ignored { get; init; } = [];
    public bool EmployerSite { get; init; }
    public bool Valid => Evidence is { Length: <= 12 } && Corrections is { Length: <= 23 }
        && Evidence.All(d => d is { Valid: true, Source: not DetailSource.Confirmed })
        && Corrections.All(d => d is { Valid: true, Source: DetailSource.Confirmed })
        && Ignored is { Length: <= 6 } && Ignored.All(t => t is { Length: > 0 and <= 240 } && !t.Any(char.IsControl))
        && Corrections.DistinctBy(d => d.Field).Count() == Corrections.Length;

    public VacancyTerms Correct(JobField field, string text)
    {
        var removed = Corrections.Where(d => d.Field != field);
        return this with
        {
            Corrections = text.Length == 0 ? [.. removed] : [new(field, text, text, DetailSource.Confirmed), .. removed],
        };
    }

    public static VacancyTerms Read(string text, bool pasted = false, string[]? metadata = null)
    {
        List<JobDetail> found = [];
        void Include(string line, DetailSource source)
        {
            if (line.Length is 0 or > 240 || line.Any(char.IsControl))
            {
                return;
            }
            foreach (var detail in ConditionReader.Read(line, source))
            {
                if (found.Count < 12 && !found.Contains(detail))
                {
                    found.Add(detail);
                }
            }
        }

        foreach (var item in metadata ?? [])
        {
            Include(item, DetailSource.Metadata);
        }
        foreach (string sentence in ConditionReader.Lines(text))
        {
            Include(sentence.Trim(), pasted ? DetailSource.Pasted : DetailSource.Listing);
            if (found.Count == 12)
            {
                break;
            }
        }
        return new([.. found], []);
    }
}

/// <summary>Preserve the exact sentence. A remote role alone says nothing about geographic restrictions.</summary>
internal static partial class ConditionReader
{
    public static string[] Lines(string text) => Sentences().Split(text);

    public static IEnumerable<JobDetail> Read(string line, DetailSource source)
    {
        string lower = line.ToLowerInvariant();
        JobDetail Item(JobField f, string? value = null) => new(f, value ?? line, line, source);
        bool Has(string part) => lower.Contains(part, StringComparison.Ordinal);
        var pay = line.Any(char.IsDigit) ? SalaryRange.Parse(line) : null;
        if (pay is not null && !Has("bonus only") && !Has("allowance") && !Has("budget"))
        {
            yield return Item(Has("base pay") || Has("base salary") ? JobField.BasePay
                : Has("total compensation") || Has(" ote ") ? JobField.TotalPay : JobField.Salary);
        }

        if (Has("salary undisclosed") || Has("salary not disclosed") || Has("competitive salary"))
        {
            yield return Item(JobField.Disclosed, "No");
        }
        if (Work().IsMatch(lower) && !Has("not remote") && !Has("not a remote") && !Has("no remote")
            && !Has("remote access") && !Has("remote team") && !Has("remote or") && !Has("or remote"))
        {
            yield return Item(JobField.Workplace, Has("hybrid") ? "Hybrid"
                : Has("on-site") || Has("onsite") ? "On-site" : "Remote");
        }

        var eligible = Region().Match(line);
        if (eligible.Success && !Has("except") && !Has("excluding") && !Has("not ") && !Has("cannot"))
        {
            yield return Item(JobField.Eligibility, eligible.Groups[1].Value.Trim(' ', '.', ','));
        }

        if (Employment().Match(lower) is { Success: true } work)
        {
            yield return Item(JobField.Employment, work.Value);
        }
        if (Has("sponsor") && !Has("may ") && !Has("case by case"))
        {
            if (Has("no sponsorship") || Has("cannot sponsor") || Has("no visa sponsorship") || Has("unable to sponsor")
                || Has("sponsorship is not available") || Has("sponsorship not available") || Has("do not sponsor"))
            {
                yield return Item(JobField.Sponsorship, "No");
            }
            else if (Has("sponsorship available") || Has("sponsorship is available") || Has("offer visa sponsorship"))
            {
                yield return Item(JobField.Sponsorship, "Yes");
            }
        }

        if (Has("relocation assistance") || Has("relocation support"))
        {
            if (Has("no relocation") || Has("not available"))
            {
                yield return Item(JobField.Relocation, "No");
            }
            else if (Has("provided") || Has("available") || Has("we offer"))
            {
                yield return Item(JobField.Relocation, "Yes");
            }
        }
        if (!line.EndsWith('.') && line.Split(" at ", 2) is [var role, var employer] && role.Length > 0 && employer.Length > 0)
        {
            yield return Item(JobField.Role, role);
            yield return Item(JobField.Seniority, role);
        }
        if (Has("office") && Has("day"))
        {
            yield return Item(JobField.OfficeDays);
        }
        if (Has("travel"))
        {
            yield return Item(JobField.Travel);
        }
        if (Has("weekend") || Has("shift") || Has("part-time") || Has("full-time"))
        {
            yield return Item(JobField.Schedule);
        }
        if (Has("hours"))
        {
            yield return Item(JobField.Hours);
        }
        if (Has("time zone") || Has("timezone") || Has("utc") || Has("gmt"))
        {
            yield return Item(JobField.TimeZone);
        }
        if (Has("years") && Has("experience"))
        {
            yield return Item(JobField.Experience);
        }
        if (Has("interview"))
        {
            yield return Item(JobField.Interview);
        }
        if (Has("individual contributor") || Has("management role"))
        {
            yield return Item(JobField.Leadership);
        }
        if (Has("industry:"))
        {
            yield return Item(JobField.Industry);
        }
        if (lower.StartsWith("location:", StringComparison.Ordinal) && line[9..].Trim() is { Length: > 0 } city)
        {
            yield return Item(JobField.Location, city);
        }
        if (Has("assignment") || Has("test project"))
        {
            yield return Item(JobField.Other);
        }
    }

    [GeneratedRegex(@"(?<=[.!?])\s+|[\r\n;]+")]
    private static partial Regex Sentences();

    [GeneratedRegex(@"\b(?:fully remote|remote|hybrid|on-site|onsite)\b")]
    private static partial Regex Work();

    [GeneratedRegex(@"\b(?:permanent|contract(?:or)?|freelance|temporary|fixed-term|internship)\b")]
    private static partial Regex Employment();

    [GeneratedRegex(@"\b(?:remote(?: work)?[ :,–-]+|applicants (?:based )?(?:from|in) |residing (?:anywhere )?in |must (?:live|be based|reside) in |eligible locations?: )(?:(?:within|in|from) )?((?:worldwide|anywhere|[a-z][a-z -]{1,48}))(?:[,.!]|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Region();
}
