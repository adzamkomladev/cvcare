using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;

namespace CvCare.Tests.Application;

public sealed class RankingDiscoveryTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);

    [Theory]
    [InlineData("Closes 2027-01-03")]
    [InlineData("Applications close on 3 January 2027")]
    [InlineData("Closing date: 3 Jan 2027")]
    [InlineData("Apply by January 3, 2027")]
    public void Reads_only_explicit_dates(string excerpt) =>
        Assert.Equal(new DateOnly(2027, 1, 3), JobSignals.ClosingDate(excerpt));

    [Theory]
    [InlineData("Posted 2027-01-03")]
    [InlineData("Apply by 3 Jan")]
    [InlineData("Closes 01/03/2027")]
    [InlineData("Closing date 2027-02-31")]
    [InlineData("Deadline 2027-03-01. Apply by 2027-02-01.")]
    public void Leaves_uncertain_or_conflicting_deadlines_unknown(string excerpt) =>
        Assert.Null(JobSignals.ClosingDate(excerpt));

    [Fact]
    public void Reviewed_advert_overrides_the_summary_and_only_visible_cv_terms_count()
    {
        Opportunity job = new("Dev", "https://jobs.example.org/1", "Rust. Closes 2027-01-03") { IsSummary = true };
        var signals = JobSignals.Read(job, "Write Go and C# with Rust.");
        Assert.True(signals.Reviewed);
        Assert.Null(signals.Deadline);
        var comparison = JobComparison.Assess(job, signals, ["Go"], []);
        CvDocument cv = new([new Paragraph(Ink.Contact, "Rust"), new Paragraph(Ink.Headline, "Go")],
            [new PaperSection("Skills", false, [new PaperItem([new Paragraph(Ink.Skill, "C++"),
                new Paragraph(Ink.Skill, "C#", false)])])], PaperStyle.Classic);
        Assert.Equal(["Go"], comparison.Compare(cv));
        Assert.Equal(["Go"], comparison.Shared);
        Assert.Contains("C#", comparison.Missing);
    }

    [Fact]
    public void Ranking_is_stable_and_dismissal_preferences_are_reversible()
    {
        var less = new DiscoveryState().PreferLess("Java").PreferLess("JAVA");
        Assert.Single(less.Deprioritised);
        Assert.True(less.Valid);
        var soon = Match(1, "Go and Java. Closes 2027-01-01", less);
        var strong = Match(2, "Go and C#");
        var closed = Match(3, "Go and C#. Closes 2026-12-29");
        var next = Match(4, "Go. Closes 2027-01-03");
        JobComparison[] all = [closed, strong, soon, next];
        Assert.Equal([next, strong, soon, closed], JobComparison.Sort(all, JobOrder.Recommended, Today));
        Assert.Equal([soon, next, strong, closed], JobComparison.Sort(all, JobOrder.ClosingSoon, Today));
        Assert.Equal(strong, JobComparison.Sort(all, JobOrder.BestMatch, Today).First());
        Assert.Equal(all, JobComparison.Sort(all, JobOrder.Original, Today));
        Assert.Null(Match(1, "Java", less.ForgetPreference("Java")).Downranked);
        Assert.Null(Match(1, "JavaScript", less).Downranked);
    }

    [Fact]
    public void Recurring_terms_need_two_distinct_jobs_and_exclude_existing_evidence()
    {
        var first = Match(1, "Use Terraform with C# and Terraform.");
        var second = Match(2, "Learn Terraform and SQL with Go.");
        Assert.Empty(JobComparison.Gaps([first, first]));
        Assert.Equal(("Terraform", 2), Assert.Single(JobComparison.Gaps([first, second, first])));
    }

    private static JobComparison Match(int id, string text, DiscoveryState? state = null)
    {
        Opportunity job = new("Developer", $"https://jobs.example.org/{id}", text);
        return JobComparison.Assess(job, JobSignals.Read(job), ["Go", "C#"], state?.Deprioritised ?? []);
    }
}
