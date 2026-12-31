using CvCare.Domain.Jobs;

namespace CvCare.Tests.Domain;

public sealed class AdvertCheckTests
{
    private static readonly DateTimeOffset Now = new(2027, 5, 1, 14, 0, 0, TimeSpan.Zero);
    private const string Header = "Engineer at Acme\nJob ID: A123\n";
    private static readonly Opportunity Job = new("Engineer at Acme", "https://example.org/1", "Go required. Apply by 12 May 2027.");

    [Fact]
    public void Stored_requirements_replace_stale_search_terms_even_after_a_failed_recheck()
    {
        var job = AdvertCheck.Observe(Job, Header + "Terraform required.", Now);
        var saved = AdvertCheck.Failed(job, Now.AddDays(1), CheckState.TimedOut);
        var signals = JobSignals.Read(saved);
        Assert.Contains("Terraform", signals.TermsFound);
        Assert.DoesNotContain("Go", signals.TermsFound);
        Assert.False(signals.Reviewed);
        Assert.Equal(Job.Deadline, signals.Deadline);
    }

    [Fact]
    public void Copying_a_listing_recomputes_its_canonical_link_and_rejects_invalid_links()
    {
        var redirected = Job with { Url = "https://another.org/2?utm_campaign=click&job=456#top" };
        Assert.Equal("https://another.org/2?job=456", redirected.Identity);
        Assert.Equal("https://example.org/1", Job.Identity);
        Assert.False((redirected with { Url = "file:///private" }).Usable);
    }

    [Fact]
    public void A_missing_date_does_not_erase_an_earlier_warning_or_hide_an_upcoming_saved_deadline()
    {
        var job = AdvertCheck.Observe(Job, Header + "Closes 2027-05-03.", Now);
        job = AdvertCheck.Observe(job, Header + "Go required.", Now.AddDays(1));
        job = AdvertCheck.Observe(job, Header + "Go preferred.", Now.AddDays(2));
        Assert.True(job.Usable);
        Assert.Equal(new DateOnly(2027, 5, 3), AdvertCheck.WarnOn(job));
        Assert.Equal(Job.Deadline, AdvertCheck.WarnOn(job, new DateOnly(2027, 5, 5)));
        Assert.Equal("Closes 2027-05-03", job.Check!.ProposalQuote);
        Assert.Equal(new DateOnly(2027, 5, 3), AdvertCheck.Decide(job, true).Deadline);
    }

    [Fact]
    public void Only_the_applicant_can_replace_a_known_date_and_a_rejected_change_stays_quiet()
    {
        const string earlier = Header + "Apply by 3 May 2027.";
        var job = AdvertCheck.Observe(Job, earlier, Now);
        Assert.True(job.Check!.Pending);
        Assert.Equal(Job.Deadline, job.Deadline);
        Assert.Equal(new DateOnly(2027, 5, 3), AdvertCheck.WarnOn(job));
        Assert.Equal(AdvertCheck.WarnOn(job), AdvertCheck.Decide(job, true).Deadline);
        var kept = AdvertCheck.Observe(AdvertCheck.Decide(job, false), earlier, Now.AddDays(1));
        Assert.False(kept.Check!.Pending);
        Assert.Equal(Job.Deadline, AdvertCheck.WarnOn(kept));
        var later = AdvertCheck.Observe(kept, Header + "Closes 2027-06-25.", Now);
        Assert.True(later.Check!.Pending);
        Assert.Equal(Job.Deadline, AdvertCheck.WarnOn(later));
    }

    [Fact]
    public void Rechecking_and_failures_preserve_the_last_change_without_persisting_the_whole_page()
    {
        var first = AdvertCheck.Observe(Job, Header + "Go preferred. Internal notes. Apply by 12 May 2027.", Now);
        const string page = Header + "Go required. Apply by 12 May 2027.";
        var second = AdvertCheck.Observe(first, page, Now.AddDays(1), true);
        var third = AdvertCheck.Observe(second, page, Now.AddDays(2));
        Assert.True(second.Check!.Latest!.Pasted);
        Assert.Equal(CheckState.Changed, second.Check.State);
        Assert.Equal(CheckState.Unchanged, third.Check!.State);
        Assert.True(third.Check.NeedsReview);
        Assert.All(third.Conditions!.Evidence, item => Assert.Equal(DetailSource.Listing, item.Source));
        Assert.Equal(["Go preferred."], third.Check.Previous!.Requirements);
        foreach (var state in Enum.GetValues<CheckState>().Where(s => s >= CheckState.Unverified))
        {
            var failed = AdvertCheck.Failed(third, Now.AddDays(3), state);
            Assert.Same(third.Check.Latest, failed.Check!.Latest);
            Assert.Equal(third.Deadline, failed.Deadline);
            Assert.True(failed.Usable);
        }
    }

    [Theory]
    [InlineData("Sign in to continue", CheckState.Unverified)]
    [InlineData("Page not found", CheckState.Unverified)]
    [InlineData("Another vacancy. This job has been filled.", CheckState.Unverified)]
    [InlineData("Engineer at Acme\nJob ID: A999", CheckState.Different)]
    [InlineData("Engineer at Another Co\nJob ID: A123", CheckState.Different)]
    [InlineData("Editor at Acme\nJob ID: A123", CheckState.Different)]
    [InlineData("Engineer at Acme\nThis job has been filled.", CheckState.Closed)]
    [InlineData("Engineer at Acme\nThis position is now closed temporarily.", CheckState.Changed)]
    [InlineData("Engineer at Acme\nApplications closed last year.", CheckState.Changed)]
    public void Only_an_explicit_statement_about_this_job_counts_as_closure(string text, CheckState state)
    {
        var first = AdvertCheck.Observe(Job, Header, Now);
        var next = AdvertCheck.Observe(first, text, Now.AddDays(1));
        Assert.Equal(state, next.Check!.State);
        Assert.Equal(Job.Deadline, next.Deadline);
        Assert.False(next.Archived);
    }

    [Fact]
    public void Fifty_date_readings_preserve_ambiguous_missing_and_conflicting_evidence()
    {
        for (int day = 1; day <= 10; day++)
        {
            string date = $"2027-06-{day:D2}";
            var read = AdvertCheck.Observe(Job, Header + "Closes " + date, Now);
            Assert.Equal(new DateOnly(2027, 6, day), read.Check!.Latest!.Deadline);
            foreach (var text in new[] { $"Deadline {day}/4/2027", "No deadline", $"Apply by {date} 09:00",
                $"Closes {date}. Deadline 2027-08-01" })
            {
                var missing = AdvertCheck.Observe(read, Header + text, Now);
                Assert.Null(missing.Check!.Latest!.Deadline);
                Assert.Equal(Job.Deadline, missing.Deadline);
                Assert.True(missing.Check.NeedsReview);
            }
        }
    }
}
