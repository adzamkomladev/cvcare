using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private void Requirements(Listing row)
    {
        var fit = row.Assessment;
        Text("Matching words can point to evidence. Check the wording and experience yourself.").Small().Muted().Wrap();
        if (fit.Requirements.Length == 0)
        {
            Text("No clear requirements captured. Review the advert or paste its text in Check history.").Wrap();
            return;
        }

        foreach (var (index, item) in fit.Requirements.Index())
        {
            using (Column(id: index).Gap(6))
            {
                Text(item.Desired ? "Desirable" : "Requirement").Small().Muted();
                Text(item.Quote).Wrap().Bold();
                var excerpt = SourceLine(item);
                if (excerpt is not null)
                {
                    string label = item.ProfileOnly ? "Career profile only" : "Selected source";
                    Text($"{label} · {excerpt}").Wrap();
                }
                else
                {
                    Text(item.InCv ? "Terms appear across the selected source. Check the supporting lines."
                        : item.ProfileOnly ? "Check your career profile for these terms."
                        : "No clear supporting evidence found.").Small().Wrap();
                }

                if (row.Kept)
                {
                    Checkbox("Irrelevant for this job", item.Ignored, IgnoreRequirementCommand(index)).Disabled(Busy);
                }
            }
        }
        if (row.Kept)
        {
            Checkbox("I reviewed these requirements", fit.Job.Conditions?.ReviewedRequirements == true,
                ConfirmRequirementsCommand(fit.Job)).Disabled(Busy);
        }
        if (fit.Requirements.Any(r => r.ProfileOnly))
        {
            Button("Open career profile", OpenProfileCommand, ButtonKind.Link).AlignSelf(Align.Start);
        }
    }

    private string? SourceLine(RequirementReview review)
    {
        if (review.Terms.Length == 0 || !review.InCv && !review.ProfileOnly)
        {
            return null;
        }
        var lines = review.InCv ? _sourceLines : _personalLines;
        return lines.FirstOrDefault(l => l.Length <= 300 && review.Terms.All(t => JobTerms.Contains(l, t)));
    }

    [Command]
    private void OpenProfile() => open(Section.Profile);

    [Command]
    private void ConfirmRequirements(Opportunity job)
    {
        var terms = job.Conditions ?? new VacancyTerms([], []);
        Replace(job, job with { Conditions = terms with { ReviewedRequirements = !terms.ReviewedRequirements } });
    }

    [Command]
    private void IgnoreRequirement(int index)
    {
        if (_rows.FirstOrDefault(r => r.Match.Job.Identity == _assessing)?.Assessment is not { } fit)
        {
            return;
        }
        var line = fit.Requirements[index];
        var terms = fit.Job.Conditions ?? new VacancyTerms([], []);
        string[] ignored = line.Ignored ? [.. terms.Ignored.Where(t => t != line.Quote)] : [.. terms.Ignored, line.Quote];
        Replace(fit.Job, fit.Job with { Conditions = terms with { Ignored = ignored } });
    }

    private void Preparation(Listing row)
    {
        var fit = row.Assessment;
        var ready = ApplicationReadiness.For(fit, row.Linked);
        Text(fit.Next).Bold();
        Step("Advert checked", ready.Reviewed ? "Checked" : "Review source");
        Step("Required conditions", fit.Conflicts > 0 ? "Conflict" : fit.Unknown > 0 ? "Confirm details"
            : fit.Confirmed > 0 ? "Met" : "None set");
        Step("Requirements reviewed", ready.RequirementsChecked ? "Reviewed" : "Pending");
        Step("Evidence to check", !fit.Checked || fit.Requirements.Length == 0 ? "Review advert"
            : ready.Unresolved == 0 ? "No flagged gaps" : $"{ready.Unresolved} to check");
        Step("Tailored CV", ready.Drafted ? "Saved" : "Pending");
        if (row.Kept && row.Linked.MaxBy(a => a.UpdatedAt) is { } latest && !ready.Applied)
        {
            var version = new DraftReview(latest.Id.Value, latest.UpdatedAt);
            Text($"{latest.Title} · {latest.UpdatedAt.LocalDateTime:d MMM, HH:mm}").Small().Muted().Wrap();
            Checkbox("I reviewed the latest draft",
                fit.Job.Conditions?.ReviewedDraft == version, ReviewDraftCommand(row))
                .Disabled(Busy);
        }
        Step("Application", ready.Applied ? "Recorded" : "No submission recorded");
        Text("Review your CV before submitting. Only you can apply and record a submission.").Small().Muted().Wrap();
        Button("Review requirements", AssessmentTabCommand(ReviewSection.Requirements), ButtonKind.Link).AlignSelf(Align.Start);
    }

    [Command]
    private void ReviewDraft(Listing row)
    {
        var job = row.Assessment.Job;
        var latest = row.Linked.MaxBy(a => a.UpdatedAt)!;
        var terms = job.Conditions ?? new VacancyTerms([], []);
        var version = new DraftReview(latest.Id.Value, latest.UpdatedAt);
        Replace(job, job with { Conditions = terms with { ReviewedDraft = terms.ReviewedDraft == version ? null : version } });
    }

    private void Step(string name, string status)
    {
        using (Row(id: name).Gap(10).WrapItems())
        {
            Text(name).Grow().Wrap();
            Text(status).Bold().Wrap();
        }
    }
}
