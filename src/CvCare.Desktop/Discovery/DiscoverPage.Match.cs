using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Desktop.Applications;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private sealed record Listing(JobComparison Match, string Host, bool Kept, ApplicationSummary[] Linked,
        string Shared, string ProfileOnly, string Check, JobAssessment Assessment);

    // Precompute the URL lookup and labels once when results, CV or applications change.
    private Listing Describe(JobComparison item, HashSet<string> saved, PreferenceAssessment assessment)
    {
        string identity = item.Job.Identity;
        string host = Opportunity.Link(item.Job.Url)!.IdnHost;
        string shared = string.Join(", ", item.Shared.Take(6));
        string extra = _rankNote is null ? string.Join(", ", item.Signals.TermsFound.Where(_onlyProfile.Contains).Take(5)) : "";
        string check = string.Join(", ", item.Missing.Where(w => !_onlyProfile.Contains(w) || _rankNote is not null).Take(4));
        var sources = saved.Contains(identity) ? Kept.Sources(item.Job) : [_observations.GetValueOrDefault(identity) ?? item.Job];
        var fit = JobAssessment.Build(sources, ActiveProfile, _rankNote is null ? _rankTerms : [], _profileTerms, assessment);
        return new(item, host, saved.Contains(identity), [.. sources
            .SelectMany(j => workspace.History.ForVacancy(j.Identity)).DistinctBy(a => a.Id)], shared, extra, check, fit);
    }

    private void LinkedApplications(Listing row)
    {
        foreach (var app in row.Linked)
        {
            using (Row(id: app.Id.Value).Gap(8).ItemsCenter().WrapItems())
            {
                Badge(app.Status.ToString(), app.Status.Kind);
                string action = app.Status == ApplicationStatus.Draft ? "Resume draft" : "Open application";
                Button(action, VisitApplicationCommand(app), ButtonKind.Link, label: $"{action} for {row.Match.Job.Title}");
                if (app.Next is { } next)
                {
                    Text($"{next.Name} · {next.When(_today)}").Small().Bold().Wrap();
                }
                else
                {
                    Text($"Saved {app.CreatedAt.LocalDateTime:d MMM yyyy}").Small().Muted().Wrap();
                }
            }
        }
    }

    private void TermHints(Listing row)
    {
        if (row.Shared.Length > 0)
        {
            Text($"{MatchLabel} · {row.Shared}").TextColor(Colors.Success).Small().Wrap();
        }
        else
        {
            Text("No shared terms found.").Small().Muted().Wrap();
        }

        if (row.ProfileOnly.Length > 0)
        {
            Text($"In profile only · {row.ProfileOnly}").Small().Wrap();
        }

        if (row.Check.Length > 0)
        {
            Text($"Check · {row.Check}").Small().Wrap();
        }
    }
}
