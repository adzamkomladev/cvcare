using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;

namespace CvCare.Application.Discovery;

public sealed record RequirementReview(string Quote, string[] Terms, bool Desired, bool InCv, bool ProfileOnly, bool Ignored)
{
    public static RequirementReview Assess(string line, HashSet<string> cv, HashSet<string> profile, bool ignored)
    {
        string lower = line.ToLowerInvariant();
        bool desirable = lower.Contains("preferred", StringComparison.Ordinal) || lower.Contains("desirable", StringComparison.Ordinal)
            || lower.Contains("a plus", StringComparison.Ordinal) || lower.Contains("nice to have", StringComparison.Ordinal);
        string[] terms = [.. JobTerms.Keywords(line).Where(w => !Boilerplate.Contains(w))];
        bool clear = !lower.Contains("years", StringComparison.Ordinal) && !lower.Contains("year of", StringComparison.Ordinal)
            && !lower.Contains("not required", StringComparison.Ordinal) && !lower.Contains("optional", StringComparison.Ordinal);
        bool match = clear && terms.Length > 0 && terms.All(cv.Contains);
        return new(line, terms, desirable, match, clear && !match && terms.Length > 0 && terms.All(profile.Contains), ignored);
    }

    private static readonly HashSet<string> Boilerplate = [with(StringComparer.OrdinalIgnoreCase),
        "required", "requires", "require", "mandatory", "essential", "minimum", "proficient", "desirable",
        "year", "least", "candidate", "candidates", "role", "able", "experience", "must", "plus"];
}

public sealed record JobAssessment(Opportunity Job, RuleResult[] Conditions, RequirementReview[] Requirements)
{
    public int Conflicts => Count(ImportanceLevel.Required, Verdict.Conflict);
    public int Confirmed => Count(ImportanceLevel.Required, Verdict.Meets);
    public int Unknown => Count(ImportanceLevel.Required, Verdict.Unknown);
    public int Preferences => Count(ImportanceLevel.Preferred, Verdict.Meets) - Count(ImportanceLevel.Avoid, Verdict.Conflict);
    public bool Checked => Job.Check is { State: < CheckState.Closed, Latest: not null };
    public bool Closed => Job.Check?.State == CheckState.Closed;
    public string Next => Closed ? "Check closure" : Conflicts > 0 ? "Review conflict"
        : !Checked ? "Check advert" : Unknown > 0 ? "Confirm details"
        : Requirements.Any(r => !r.Ignored && !r.Desired && !r.InCv) ? "Review evidence" : "Prepare application";

    private int Count(ImportanceLevel level, Verdict result)
    {
        int matches = 0;
        foreach (var condition in Conditions)
        {
            if (condition.Rule.Level == level && condition.Result == result)
            {
                matches++;
            }
        }
        return matches;
    }

    public (int Found, int Total) Coverage(bool desired)
    {
        int found = 0;
        int total = 0;
        foreach (var item in Requirements)
        {
            if (item.Desired == desired && !item.Ignored)
            {
                total++;
                if (item.InCv)
                {
                    found++;
                }
            }
        }
        return (found, total);
    }

    private double Share(bool desired)
    {
        var (found, total) = Coverage(desired);
        return Checked && total != 0 ? (double)found / total : -1;
    }

    public static JobAssessment Build(Opportunity[] sources, JobPreferences? profile, HashSet<string> cv, HashSet<string> personal,
        PreferenceAssessment? assessment = null)
    {
        var job = sources[0];
        var reviews = job.Check?.Latest?.Requirements ?? [];
        RuleResult[] conditions = [];
        if (profile is not null)
        {
            assessment ??= new();
            conditions = new RuleResult[profile.Rules.Length];
            for (int i = 0; i < conditions.Length; i++)
            {
                conditions[i] = assessment.Evaluate(profile.Rules[i], sources, profile.Conversion);
            }
        }
        return new(job, conditions,
            [.. reviews.Select(line => RequirementReview.Assess(line, cv, personal, job.Conditions?.Ignored.Contains(line) == true))]);
    }

    public static IEnumerable<T> Prioritise<T>(IEnumerable<T> rows, Func<T, JobAssessment> assess, DateOnly today)
    {
        return rows.Select(row =>
        {
            var fit = assess(row);
            return (Row: row, Fit: fit, Deadline: AdvertCheck.WarnOn(fit.Job, today));
        })
            .OrderBy(x => x.Fit.Closed || x.Deadline < today)
            .ThenBy(x => x.Fit.Conflicts)
            .ThenByDescending(x => x.Fit.Confirmed)
            .ThenBy(x => x.Fit.Unknown)
            .ThenByDescending(x => x.Fit.Share(false))
            .ThenByDescending(x => x.Fit.Preferences)
            .ThenByDescending(x => x.Fit.Share(true))
            .ThenBy(x => x.Deadline ?? DateOnly.MaxValue)
            .Select(x => x.Row);
    }
}

public sealed record ApplicationReadiness(bool Reviewed, bool RequirementsChecked, int Unresolved, bool Drafted, bool Applied)
{
    public static ApplicationReadiness For(JobAssessment fit, IReadOnlyList<ApplicationSummary> applications) =>
        new(fit.Checked, fit.Job.Conditions?.ReviewedRequirements == true,
            fit.Requirements.Count(r => !r.Ignored && !r.Desired && !r.InCv), applications.Count > 0,
            applications.Any(a => a.Status is ApplicationStatus.Applied or ApplicationStatus.Interviewing or ApplicationStatus.Offer
                || a.Outcome?.AppliedOn is not null));
}
