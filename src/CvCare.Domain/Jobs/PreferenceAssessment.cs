namespace CvCare.Domain.Jobs;

public sealed record RuleResult(PreferenceRule Rule, Verdict Result, JobDetail? Proof, bool Disagreement);

/// <summary>Evidence from linked adverts stays separate. A user correction on the preferred source resolves a conflict.</summary>
public sealed class PreferenceAssessment
{
    private readonly Dictionary<string, SalaryRange?> _pay = [];

    // Per ranking pass. Discard raw salary text and parsed values with the view that requested them.
    private SalaryRange? Pay(string text)
    {
        if (!_pay.TryGetValue(text, out var parsed))
        {
            _pay[text] = parsed = SalaryRange.Parse(text);
        }
        return parsed;
    }

    public RuleResult Evaluate(PreferenceRule rule, IReadOnlyList<Opportunity> sources, Exchange? rate)
    {
        JobDetail? proof = null;
        Verdict? known = null;
        var floor = PreferenceRule.Monetary(rule.Field) ? Pay(rule.Value) : null;
        foreach (var source in sources)
        {
            if (source.Conditions?.Corrections.FirstOrDefault(d => d.Field == rule.Field) is { } correction)
            {
                var value = Assess(rule, correction, floor, rate);
                if (source == sources[0])
                {
                    return new(rule, value, correction, false);
                }
                if (known is not null && value != known)
                {
                    return new(rule, Verdict.Unknown, null, true);
                }
                known = value;
                proof = correction;
                continue;
            }

            if (source.Check is not { State: < CheckState.Closed, Latest: { } read })
            {
                continue;
            }

            foreach (var detail in Evidence(source, read, rule.Field))
            {
                if (rule.Field == JobField.Skill && !JobTerms.Contains(detail.Value, rule.Value))
                {
                    continue;
                }
                var value = Assess(rule, detail, floor, rate);
                if (known is not null && value != known)
                {
                    return new(rule, Verdict.Unknown, null, true);
                }
                known = value;
                proof = detail;
            }
        }
        return new(rule, known ?? Verdict.Unknown, proof, false);
    }

    private static IEnumerable<JobDetail> Evidence(Opportunity job, JobObservation read, JobField field)
    {
        var origin = read.Pasted ? DetailSource.Pasted : DetailSource.Listing;
        if (field == JobField.Skill)
        {
            foreach (var requirement in read.Requirements)
            {
                yield return new(field, requirement, requirement, origin);
            }
        }
        if (field == JobField.Location && read.Location.Length > 0)
        {
            yield return new(field, read.Location, read.Location, origin);
        }

        foreach (var item in job.Conditions?.Evidence ?? [])
        {
            if (field == item.Field || field == JobField.Disclosed && PreferenceRule.Monetary(item.Field)
                || field == JobField.Salary && item.Field == JobField.BasePay)
            {
                yield return item;
            }
        }
    }

    private Verdict Assess(PreferenceRule rule, JobDetail detail, SalaryRange? floor, Exchange? rate)
    {
        var result = Match(rule, detail, floor, rate);
        if (rule.Level != ImportanceLevel.Avoid || result == Verdict.Unknown)
        {
            return result;
        }
        return result == Verdict.Meets ? Verdict.Conflict : Verdict.Meets;
    }

    private Verdict Match(PreferenceRule rule, JobDetail detail, SalaryRange? floor, Exchange? rate)
    {
        string value = detail.Value;
        if (floor is not null)
        {
            return Pay(value)?.Compare(floor, rate) ?? Verdict.Unknown;
        }

        if (rule.Field == JobField.Disclosed && PreferenceRule.Monetary(detail.Field))
        {
            value = "Yes";
        }
        if (rule.Field == JobField.Eligibility)
        {
            if (value.Equals("worldwide", StringComparison.OrdinalIgnoreCase)
                || value.Equals("anywhere", StringComparison.OrdinalIgnoreCase))
            {
                return Verdict.Meets;
            }

            bool only = value.EndsWith(" only", StringComparison.OrdinalIgnoreCase);
            string region = only ? value[..^5] : value;
            if (AdvertEvidence.Equal(region, rule.Value))
            {
                return Verdict.Meets;
            }
            // A country and a continent can overlap. Restrict negative conclusions to explicit country exclusions.
            return only && Countries.Contains(region) && Countries.Contains(rule.Value) ? Verdict.Conflict : Verdict.Unknown;
        }

        if (AdvertEvidence.Equal(value.TrimEnd('.'), rule.Value.TrimEnd('.')))
        {
            return Verdict.Meets;
        }

        if (rule.Field is JobField.Workplace or JobField.Sponsorship or JobField.Relocation or JobField.Disclosed)
        {
            return Verdict.Conflict;
        }
        if (rule.Field == JobField.Employment && Contracts.Contains(value) && Contracts.Contains(rule.Value))
        {
            return Verdict.Conflict;
        }

        if (rule.Field is JobField.TimeZone or JobField.OfficeDays or JobField.Hours or JobField.Experience)
        {
            return Verdict.Unknown;
        }

        bool negated = Negation.Any(t => JobTerms.Contains(value, t));
        return !negated && JobTerms.Contains(value, rule.Value) ? Verdict.Meets : Verdict.Unknown;
    }

    private static readonly string[] Negation = ["no", "without", "not", "never", "optional"];
    private static readonly HashSet<string> Contracts = [with(StringComparer.OrdinalIgnoreCase),
        "permanent", "contract", "temporary", "internship", "freelance"];
    private static readonly HashSet<string> Countries = [with(StringComparer.OrdinalIgnoreCase),
        "UK", "USA", "Canada", "Ghana", "Nigeria", "Kenya", "South Africa", "Germany", "France", "Spain", "India",
        "Australia", "Ireland", "Belgium", "Netherlands", "Japan", "Italy", "Poland", "Brazil", "Mexico", "New Zealand"];
}
