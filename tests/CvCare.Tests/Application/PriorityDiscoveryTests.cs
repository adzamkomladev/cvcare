using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;

namespace CvCare.Tests.Application;

public sealed class PriorityDiscoveryTests
{
    private static readonly Opportunity Job = new("Engineer at Acme", "https://example.org/one", "Remote. Worldwide. USD 90000/year");
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static readonly JobPreferences Profile = new(Guid.NewGuid(), "International", [
        new(JobField.Eligibility, ImportanceLevel.Required, "Ghana"),
        new(JobField.Workplace, ImportanceLevel.Required, "Remote"),
        new(JobField.Sponsorship, ImportanceLevel.Required, "Yes"),
        new(JobField.Salary, ImportanceLevel.Preferred, "USD 60000/year"),
        new(JobField.Schedule, ImportanceLevel.Avoid, "weekend")]);

    private static Opportunity Read(string text) => AdvertCheck.Observe(Job, "Engineer at Acme\n" + text, Now);

    [Fact]
    public void One_hundred_assessments_keep_mandatory_conflicts_below_uncertainty_and_proven_matches()
    {
        for (int i = 0; i < 100; i++)
        {
            string tool = "Cloud" + i;
            string description = $"\n{tool} required. Terraform preferred.";
            JobAssessment Fit(Opportunity job) => JobAssessment.Build([job], Profile, [tool], ["Terraform"]);
            var best = Fit(Read("Remote worldwide. Visa sponsorship available. USD 65000/year." + description));
            var maybe = Fit(Read("Fully remote." + description));
            var conflict = Fit(Read("Remote UK only. No sponsorship. Weekend shifts." + description));
            Assert.Equal(3, best.Confirmed);
            Assert.Equal(1, best.Preferences);
            Assert.Equal(2, maybe.Unknown);
            Assert.Equal(2, conflict.Conflicts);
            Assert.Equal(-1, conflict.Preferences);
            Assert.Equal((1, 1), best.Coverage(false));
            Assert.Equal((0, 1), best.Coverage(true));
            Assert.True(best.Requirements[1].ProfileOnly);
            Assert.Equal([best, maybe, conflict], JobAssessment.Prioritise([conflict, maybe, best], a => a, new DateOnly(2027, 1, 1)));
        }
    }

    [Fact]
    public void Summaries_failures_and_regional_ambiguity_do_not_establish_eligibility()
    {
        var checkedJob = Read("Remote in Europe. Visa sponsorship may be available.");
        Assert.Equal(2, JobAssessment.Build([checkedJob], Profile, [], []).Unknown);
        foreach (var job in new[] { Job, Job with { IsSummary = true }, AdvertCheck.Failed(checkedJob, Now, CheckState.Different) })
        {
            var fit = JobAssessment.Build([job], Profile, [], []);
            Assert.Equal(3, fit.Unknown);
            Assert.False(ApplicationReadiness.For(fit, []).Reviewed);
        }
    }

    [Fact]
    public void A_skill_term_cannot_verify_years_of_experience()
    {
        var fit = JobAssessment.Build([Read("5 years of Terraform experience required.")], Profile, ["Terraform"], ["Terraform"]);
        Assert.False(Assert.Single(fit.Requirements).InCv);
        Assert.False(fit.Requirements[0].ProfileOnly);
    }

    [Fact]
    public void Linked_sources_disagree_until_the_user_confirms_the_preferred_source()
    {
        var a = Read("Fully remote.");
        var b = Read("Hybrid.") with { Url = "https://example.org/two" };
        var rule = Profile.Rules[1];
        var result = new PreferenceAssessment().Evaluate(rule, [a, b], null);
        Assert.True(result.Disagreement);
        Assert.Equal(Verdict.Unknown, result.Result);
        var edited = a with { Conditions = a.Conditions!.Correct(JobField.Workplace, "Remote") };
        Assert.Equal(Verdict.Meets, new PreferenceAssessment().Evaluate(rule, [edited, b], null).Result);
    }
}
