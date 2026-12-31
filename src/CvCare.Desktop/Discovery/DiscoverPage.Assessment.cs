using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private enum ReviewSection { Overview, Requirements, Preparation }
    private ReviewSection _part;
    private string? _assessing;
    private bool _correcting;

    [Command]
    private void AssessJob(Opportunity job)
    {
        CloseDetails();
        Hide();
        _comparing = null;
        _assessing = job.Identity;
        _part = ReviewSection.Overview;
        _correcting = false;
    }

    [Command]
    private void PrepareJob(Opportunity job)
    {
        AssessJob(job);
        _part = ReviewSection.Preparation;
    }

    [Command]
    private void BackToJobs()
    {
        _assessing = null;
        _problem = null;
    }

    [Command]
    private void AssessmentTab(ReviewSection part) => _part = part;

    private void ReviewJob(Listing row)
    {
        var job = row.Match.Job;
        using (Row().Gap(12).WrapItems().ItemsCenter())
        {
            Button(_comparisonMode ? "Back to comparison" : "Back to jobs", BackToJobsCommand, ButtonKind.Ghost).Disabled(Busy);
            RankPicker();
            PreferencePicker();
        }
        RankNote();
        using (Sheet("review-job", 14))
        {
            using (Row().Gap(10).WrapItems().ItemsCenter())
            {
                Text(job.Title).AsHeading().Grow().Wrap();
                Button(row.Host, VisitCommand(job), ButtonKind.Link).Tooltip(job.Url);
            }
            using (CurrentUi.TabStrip("Job review", wrap: true))
            {
                Tab("Overview", _part == ReviewSection.Overview, AssessmentTabCommand(ReviewSection.Overview), id: 0);
                Tab("Requirements", _part == ReviewSection.Requirements, AssessmentTabCommand(ReviewSection.Requirements), id: 1);
                Tab("Preparation", _part == ReviewSection.Preparation, AssessmentTabCommand(ReviewSection.Preparation), id: 2);
            }

            if (_part == ReviewSection.Overview)
            {
                Overview(row);
            }
            else if (_part == ReviewSection.Requirements)
            {
                Requirements(row);
            }
            else
            {
                Preparation(row);
            }

            Rule();
            using (Row().Gap(8).WrapItems().ItemsCenter())
            {
                Button("Review advert", ReadForJobCommand(job), ButtonKind.Primary).Disabled(Busy)
                    .Tooltip("Fetch this page before opening it in Tailor a CV");
                Button("Review with AI", PreviewShortlistCommand, ButtonKind.Link).Disabled(Busy);
                if (!row.Kept)
                {
                    Button("Save job", SaveCommand(job)).Disabled(Busy);
                }
                if (Saved)
                {
                    Button("Check history", HistoryForJobCommand(job)).Disabled(Busy);
                }
            }
            LinkedApplications(row);
        }
    }

    [Command]
    private void ReadForJob(Opportunity job)
    {
        BackToJobs();
        _comparisonMode = false;
        Review(job);
    }

    [Command]
    private void HistoryForJob(Opportunity job)
    {
        BackToJobs();
        _comparisonMode = false;
        CheckDetails(job);
    }

    private void Overview(Listing row)
    {
        var fit = row.Assessment;
        var job = fit.Job;
        Text(fit.Next).Bold();
        if (job.Check is { } check)
        {
            Text($"{Status(check)} · {check.Attempted:d MMM yyyy, HH:mm}").Small().Muted().Wrap();
        }
        if (!fit.Checked)
        {
            Text("Review the advert before relying on these details. Earlier evidence may be out of date.").Small().Wrap();
        }
        if (job.Check?.Latest is null)
        {
            Text(job.IsSummary ? "AI summary" : "Search excerpt").Small().Muted();
            Text(job.Excerpt).Wrap();
        }

        if (row.Match.Signals.Deadline is { } date)
        {
            Text($"Closing date · {date:d MMM yyyy}").Wrap();
        }
        if (fit.Conditions.Length > 0)
        {
            foreach (var (i, item) in fit.Conditions.Index())
            {
                using (Column(id: i).Gap(4))
                {
                    using (Row().Gap(10).WrapItems())
                    {
                        Text(item.Rule.Description).Grow().Wrap();
                        Text(Decision(item)).Bold().Wrap();
                    }
                    if (item.Proof is { } detail && !fit.Conditions.Take(i).Any(c => c.Proof?.Quote == detail.Quote))
                    {
                        Text($"{detail.Source} · {detail.Quote}").Small().Muted().Wrap();
                    }
                }
            }
            if (ActiveProfile?.Conversion is { } rate)
            {
                Text($"Manual rate · 1 {rate.From} = {rate.Factor} {rate.To}").Small().Muted().Wrap();
            }
        }
        Text("Best for me prioritises open jobs, fewer required conflicts, confirmed conditions, mandatory terms, preferences and deadlines.")
            .Small().Muted().Wrap();
        TermHints(row);
        if (row.Match.Downranked is { } less)
        {
            Text($"Lower priority · {less}").Small().Wrap();
        }
        EvidenceDetails(row);
    }

    private static string Decision(RuleResult item) => item.Disagreement ? "Sources disagree" : item.Result switch
    {
        Verdict.Meets => "Meets",
        Verdict.Conflict => "Conflict",
        _ => "Confirm",
    };
}
