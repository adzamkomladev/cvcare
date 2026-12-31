using CvCare.Domain.Jobs;

namespace CvCare.Tests.Domain;

public sealed class ConditionsTests
{
    [Fact]
    public void Remote_modes_and_employment_types_are_independent_of_geographic_restrictions()
    {
        foreach (string mode in new[] { "Remote", "Hybrid", "On-site" })
        {
            foreach (string contract in new[] { "permanent", "contract", "freelance", "temporary", "internship" })
            {
                foreach (string area in new[] { "Canada", "Ghana", "France", "Spain", "Kenya", "Nigeria", "Berlin", "Leeds" })
                {
                    var terms = VacancyTerms.Read($"{mode}. A {contract} role. Must live in {area}.");
                    Assert.Contains(terms.Evidence, e => e.Field == JobField.Workplace && e.Value == mode);
                    Assert.Contains(terms.Evidence, e => e.Field == JobField.Employment && e.Value == contract);
                    Assert.Contains(terms.Evidence, e => e.Field == JobField.Eligibility && e.Value == area);
                }
            }
        }
        Assert.DoesNotContain(VacancyTerms.Read("Fully remote.").Evidence, e => e.Field == JobField.Eligibility);
    }

    [Theory]
    [InlineData("No remote working.", JobField.Workplace)]
    [InlineData("Remote or hybrid.", JobField.Workplace)]
    [InlineData("Partly remote.", JobField.Workplace)]
    [InlineData("Hybrid may become fully remote.", JobField.Workplace)]
    [InlineData("Remote worldwide except Ghana.", JobField.Eligibility)]
    [InlineData("Remote, with quarterly London meetings.", JobField.Eligibility)]
    [InlineData("No contract work.", JobField.Employment)]
    [InlineData("Travel budget USD 1000/month.", JobField.Salary)]
    [InlineData("USD 70000/year bonus.", JobField.Salary)]
    [InlineData("Visa sponsorship might be available.", JobField.Sponsorship)]
    public void Ambiguous_or_negated_conditions_do_not_confirm_a_match(string sentence, JobField field) =>
        Assert.DoesNotContain(VacancyTerms.Read(sentence).Evidence, e => e.Field == field);

    [Fact]
    public void Explicit_city_and_sponsorship_denial_are_distinct()
    {
        var read = VacancyTerms.Read("Hybrid in Leeds. We do not offer visa sponsorship.");
        Assert.Contains(read.Evidence, e => e.Field == JobField.Location && e.Value == "Leeds");
        Assert.Contains(read.Evidence, e => e.Field == JobField.Sponsorship && e.Value == "No");
    }

    [Fact]
    public void A_new_read_preserves_explicit_corrections_and_a_failure_preserves_the_last_reading()
    {
        var job = new Opportunity("Engineer at Acme", "https://example.org/eng", "Go");
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var read = AdvertCheck.Observe(job, "Engineer at Acme\nRemote. No visa sponsorship.", now);
        var edited = read with { Conditions = read.Conditions!.Correct(JobField.Workplace, "Hybrid") };
        var updated = AdvertCheck.Observe(edited, "Engineer at Acme\nHybrid. Visa sponsorship available.", now, true);
        Assert.Equal(CheckState.Changed, updated.Check!.State);
        Assert.Equal("Hybrid", Assert.Single(updated.Conditions!.Corrections).Value);
        Assert.All(updated.Conditions.Evidence, d => Assert.Equal(DetailSource.Pasted, d.Source));
        Assert.Same(updated.Conditions, AdvertCheck.Failed(updated, now, CheckState.Blocked).Conditions);
        Assert.Empty(updated.Conditions.Correct(JobField.Workplace, "").Corrections);
    }
}
