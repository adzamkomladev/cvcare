using CvCare.Application.Export;
using CvCare.Domain.Applications;
using CvCare.Domain.Practice;
using CvCare.Domain.Tailoring;
using CvCare.Tests.Support;

namespace CvCare.Tests.Domain;

public sealed class InterviewTests
{
    private static readonly JobApplication Job = JobApplication.Start(new(Sample.AdvertText), Sample.Brief, Sample.Cv,
        DateTimeOffset.UnixEpoch);
    private static readonly CvDocument Checked = Editions.Create(Sample.Cv, PaperStyle.Classic);

    [Fact]
    public void Only_a_confirmed_copy_is_assumed_sent()
    {
        Assert.Equal(PracticeCopy.Checked, InterviewBrief.Suggested(Job));
        var applied = Job.MoveTo(ApplicationStatus.Applied, Job.CreatedAt);
        Assert.Null(InterviewBrief.Suggested(applied));
        Assert.Null(InterviewBrief.Suggested(applied with { Sent = new(SentVersion.Other, null, Job.CreatedAt) }));
        Assert.Null(InterviewBrief.Prepare(applied, PracticeCopy.Sent, Checked, Sample.Profile));
        Assert.Null(InterviewBrief.Prepare(applied, PracticeCopy.Edited, Checked, Sample.Profile));
        var sent = applied with { Sent = new(SentVersion.Checked, Checked, Job.CreatedAt) };
        Assert.Equal(PracticeCopy.Sent, InterviewBrief.Suggested(sent));
        var changed = Sample.Profile with { Roles = [Sample.Acme with
            { Achievements = [Sample.Migration with { Text = "Different now" }] }] };
        var priority = InterviewBrief.Prepare(sent, PracticeCopy.Sent, Checked, changed)!.Priorities[0];
        Assert.Equal("Different now", priority.Current);
        Assert.Equal(Sample.Migration.Text, priority.Original?.Text);
        Assert.Equal(Sample.Cv.Summary[0].Text, priority.Wording);
    }

    [Fact]
    public void Hidden_lines_and_edits_cannot_supply_citations()
    {
        Paragraph line = Checked.Sections[0].Items[0].Lines[0];
        var edition = Checked with { Sections = [Checked.Sections[0] with { Visible = false },
            new("Edited", false, [new([line.Edit("Used Kubernetes")])])] };
        var job = Job with { Edition = edition };
        var first = InterviewBrief.Prepare(job, PracticeCopy.Edited, Checked, Sample.Profile)!.Priorities[0];
        Assert.Equal("Used Kubernetes", first.Wording);
        Assert.True(first.Edited);
        Assert.Null(first.Original);
        Assert.Equal(Sample.Migration.Text, first.Current);
        var advert = InterviewBrief.Prepare(job, PracticeCopy.Advert, Checked, Sample.Profile)!;
        Assert.All(advert.Priorities, p => Assert.Equal(Priority.AdvertOnly(p.Advert), p));
    }

    [Fact]
    public void Five_topics_use_only_real_advert_excerpts_and_handle_missing_requirements()
    {
        var brief = InterviewBrief.Prepare(Job, PracticeCopy.Checked, Checked, Sample.Profile)!;
        foreach (var focus in Enum.GetValues<InterviewFocus>())
        {
            var questions = Rehearsal.Questions(brief, focus);
            Assert.Equal(Enum.GetValues<Topic>(), questions.Select(q => q.Topic));
            Assert.Contains("Terraform", questions[3].Question, StringComparison.Ordinal);
        }

        var empty = InterviewBrief.Prepare(Job with { Posting = new("") }, PracticeCopy.Advert, Checked, Sample.Profile)!;
        Assert.Empty(empty.Priorities);
        Assert.Equal(5, Rehearsal.Questions(empty, InterviewFocus.Recruiter).Length);
    }
}
