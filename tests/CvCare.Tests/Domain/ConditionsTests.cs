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
