using System.Text.RegularExpressions;

namespace CvCare.Domain.Jobs;

/// <summary>Preserve the exact sentence. A remote role alone says nothing about geographic restrictions.</summary>
internal static partial class ConditionReader
{
    public static string[] Lines(string text) => Sentences().Split(text);

    public static IEnumerable<JobDetail> Read(string line, DetailSource source)
    {
        string lower = line.ToLowerInvariant();
        JobDetail Item(JobField f, string? value = null) => new(f, value ?? line, line, source);
        bool Has(string part) => lower.Contains(part, StringComparison.Ordinal);
        bool uncertain = Uncertain().IsMatch(lower);
        var pay = line.Any(char.IsDigit) ? SalaryRange.Parse(line) : null;
        if (pay is not null && !OtherPay().IsMatch(lower) && !uncertain)
        {
            yield return Item(Has("base pay") || Has("base salary") ? JobField.BasePay
                : Has("total compensation") || Has(" ote ") || lower.StartsWith("ote ", StringComparison.Ordinal) ? JobField.TotalPay : JobField.Salary);
        }

        if (Has("salary undisclosed") || Has("salary not disclosed") || Has("competitive salary"))
        {
            yield return Item(JobField.Disclosed, "No");
        }
        if (!uncertain && Work().Count(lower) == 1
            && !Has("remote up to") && !Has("remote access") && !Has("remote team") && !Has("remote or") && !Has("or remote"))
        {
            yield return Item(JobField.Workplace, Has("hybrid") ? "Hybrid"
                : Has("on-site") || Has("onsite") ? "On-site" : "Remote");
        }

        var eligible = Region().Match(line);
        if (!uncertain && eligible.Success && !Has("except") && !Has("excluding") && !Has("remote, with"))
        {
            yield return Item(JobField.Eligibility, eligible.Groups[1].Value.Trim(' ', '.', ','));
        }

        if (!uncertain && Employment().Match(lower) is { Success: true } work)
        {
            yield return Item(JobField.Employment, work.Value);
        }
        if (Has("sponsor") && !Has("may ") && !Has("case by case"))
        {
            if (Has("no sponsorship") || Has("cannot sponsor") || Has("no visa sponsorship") || Has("unable to sponsor")
                || Has("sponsorship is not available") || Has("sponsorship not available") || Has("do not sponsor")
                || Has("not offer visa sponsorship") || Has("cannot provide sponsorship") || Has("don’t sponsor"))
            {
                yield return Item(JobField.Sponsorship, "No");
            }
            else if (!uncertain && (Has("sponsorship available") || Has("sponsorship is available") || Has("offer visa sponsorship")))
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
            else if (!uncertain && (Has("provided") || Has("available") || Has("we offer")))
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
        else if (!uncertain && Place().Match(line) is { Success: true } place)
        {
            yield return Item(JobField.Location, place.Groups[1].Value.Trim());
        }
        if (Has("assignment") || Has("test project"))
        {
            yield return Item(JobField.Other);
        }
    }

    [GeneratedRegex(@"\b(?:would|could|possibly|potentially|may|might|not|no|cannot|never|without|optional|partly|primarily|occasionally|limited|isn't|isn’t|don’t|don't|can't|can’t)\b")]
    private static partial Regex Uncertain();

    [GeneratedRegex(@"\b(?:bonus|allowance|budget|expenses?|costs?|stipend|grant|fee|reimbursement|benefits?|commission|equity|shares?)\b")]
    private static partial Regex OtherPay();

    [GeneratedRegex(@"^(?:hybrid|on-?site) in ([\p{L} -]{2,64})[.!]?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Place();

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
