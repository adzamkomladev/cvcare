using CvCare.Application;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class ProgressTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static readonly JobApplication Draft = JobApplication.Start(new("Advert"), Sample.Brief, Sample.Cv, Now);
    private static readonly Template Layout = TemplateCatalog.Default(new());

    [Fact]
    public void The_week_includes_overdue_reminders_and_unsubmitted_deadlines_and_respects_reviewed_dates()
    {
        DateOnly today = new(2029, 4, 12);
        var upcoming = new Opportunity("Engineer", "https://jobs.example.org/new", "Closes 2029-04-19");
        var sent = upcoming with { Url = "https://jobs.example.org/applied" };
        var expired = upcoming with { Url = "https://jobs.example.org/old", ReviewedDate = new(today.AddDays(-1), today) };
        var uncertain = upcoming with { Url = "https://jobs.example.org/unsure", ReviewedDate = new(null, today) };
        var overdue = Draft.MoveTo(ApplicationStatus.Applied, Now) with
        {
            Next = new(ReminderKind.FollowUp, today.AddDays(-2)),
            Posting = new("Advert") { Source = new(sent.Url) },
        };
        var later = Draft with { Next = new(ReminderKind.Interview, today.AddDays(8)) };
        var upcomingTasks = AttentionList.Build([ApplicationSummary.From(overdue), ApplicationSummary.From(later)],
            [sent, upcoming, expired, uncertain], today);
        Assert.Equal(1, upcomingTasks.Drafts);
        Assert.Collection(upcomingTasks.Items,
            item => Assert.Equal(overdue.Id, item.Application?.Id),
            item => Assert.Equal(upcoming, item.Vacancy));
        Assert.Null(JobSignals.Read(uncertain).Deadline);
    }

    [Fact]
    public void History_keeps_the_interview_and_stops_reminders_on_rejection()
    {
        var sent = Draft.MoveTo(ApplicationStatus.Applied, Now);
        var interview = sent.MoveTo(ApplicationStatus.Interviewing, Now.AddDays(1))
            with { Next = new(ReminderKind.Interview, new DateOnly(2030, 3, 1)) };
        Assert.Same(interview, interview.MoveTo(ApplicationStatus.Interviewing, Now.AddDays(1)));
        var rejected = interview.MoveTo(ApplicationStatus.Rejected, Now.AddDays(3));
        Assert.Null(rejected.Next);
        Assert.Equal(sent.AppliedOn, rejected.AppliedOn);
        Assert.Equal([ApplicationStatus.Draft, ApplicationStatus.Applied, ApplicationStatus.Interviewing,
            ApplicationStatus.Rejected], rejected.Changes.Select(c => c.Status));
        Assert.Null(rejected.Sent);
    }

    [Fact]
    public void A_legacy_application_gains_only_the_changes_we_observe()
    {
        var legacy = Draft with { Changes = [] };
        var moved = legacy.MoveTo(ApplicationStatus.Interviewing, Now);
        Assert.Equal(new StatusChange(ApplicationStatus.Interviewing, Now), Assert.Single(moved.Changes));
        Assert.Null(moved.AppliedOn);
    }

    [Fact]
    public void Only_a_confirmed_available_version_is_kept_and_further_edits_do_not_replace_it()
    {
        Assert.Same(Draft, SubmissionRecord.Confirm(Draft, SentVersion.Checked, Layout, Now));
        var applied = Draft.MoveTo(ApplicationStatus.Applied, Now);
        Assert.Null(SubmissionRecord.Confirm(applied, SentVersion.Edited, Layout, Now).Sent);
        CvDocument edition = new([new Paragraph(Ink.Headline, "Editor")], [], PaperStyle.Modern);
        var recorded = SubmissionRecord.Confirm(applied with { Edition = edition }, SentVersion.Edited, Layout, Now);
        var revised = recorded with { Edition = Editions.Create(Sample.Cv, Layout) };
        Assert.Equal(edition, revised.Sent?.Copy);
        Assert.Same(revised, SubmissionRecord.Confirm(revised, SentVersion.Checked, Layout, Now));
        var original = SubmissionRecord.Confirm(applied, SentVersion.Checked, Layout, Now);
        Assert.Equivalent(Editions.Create(Sample.Cv, Layout), original.Sent?.Copy, strict: true);
        Assert.Null(SubmissionRecord.Confirm(applied, SentVersion.Unsure, Layout, Now).Sent?.Copy);
        Assert.Null(SubmissionRecord.Confirm(applied, SentVersion.Other, Layout, Now).Sent?.Copy);
    }
}
