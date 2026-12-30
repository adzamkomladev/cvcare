using CvCare.Application.Ports;
using CvCare.Desktop.Applications;
using CvCare.Desktop.Components;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private string? _dismissed;
    private Opportunity? _checking;
    private Opportunity? _review;
    private string _text = "";
    private int _visible = 10;

    [Command]
    private void ShowMore() => _visible += 10;

    private void Listings()
    {
        var prefs = workspace.Preferences;
        if (_screen == Screen.Results && _results is { } results)
        {
            Refinement();
            string count = results.Jobs.Count == 1 ? "1 result" : $"{results.Jobs.Count} results";
            string searches = results.Searches == 1 ? "1 search" : $"{results.Searches} searches";
            Text($"{count} · {searches} · {results.InputTokens} input and {results.OutputTokens} output tokens")
                .Small().Muted().Wrap();
            if (results.Partial)
            {
                Banner(NoticeKind.Warning, "Some sources were unavailable or could not be verified. Results may be incomplete.");
            }
        }

        if (!Saved && _dismissed is not null)
        {
            Feedback();
        }

        if (Saved && _spotlight is not null)
        {
            _spotlight = prefs.SavedJobs.FirstOrDefault(j => j.Identity == _spotlight[0].Identity) is { } target
                ? _spotlight[0] == target ? _spotlight : [target] : null;
            Button("Show all saved jobs", ShowCommand(Screen.Saved), ButtonKind.Link).AlignSelf(Align.Start);
        }

        var jobs = _screen switch
        {
            Screen.Saved => _spotlight ?? prefs.SavedJobs,
            Screen.Inbox => Data.Inbox,
            _ => _results!.Jobs,
        };
        RefreshRows(prefs, jobs);
        Ranking();
        foreach (var (fit, host, kept) in _rows.Take(_visible))
        {
            var job = fit.Job;
            using (Sheet(job.Url, 10))
            {
                Heading(job.Title);
                foreach (var app in workspace.History.ForVacancy(job.Identity))
                {
                    using (Row(id: app.Id.Value).Gap(8).ItemsCenter().WrapItems())
                    {
                        Badge(app.Status.ToString(), app.Status.Kind);
                        string action = app.Status == ApplicationStatus.Draft ? "Resume draft" : "Open application";
                        Button(action, VisitApplicationCommand(app), ButtonKind.Link, label: $"{action} for {job.Title}");
                        Text($"{app.Title} · {app.CreatedAt.LocalDateTime:d MMM yyyy}").Small().Muted().Wrap();
                    }
                }

                TimingHint(fit);
                Text(job.Excerpt).Wrap();
                if (fit.Shared.Length > 0)
                {
                    Text($"{MatchLabel} · {string.Join(", ", fit.Shared.Take(6))}").TextColor(Colors.Success).Small().Wrap();
                }
                else
                {
                    Text("No shared terms found.").Small().Muted().Wrap();
                }

                TermHints(fit);

                using (Row().Gap(8).WrapItems().ItemsCenter())
                {
                    Button($"Open {host}", VisitCommand(job), ButtonKind.Link,
                        label: $"Open source for {job.Title}").Tooltip(job.Url);
                    string status = job.IsSummary ? "AI summary · check source" : "Search excerpt only";
                    Text(_review == job ? Verification(job) : status).Small().Muted().Wrap();
                }

                using (Row().Gap(8).WrapItems())
                {
                    if (_checking == job)
                    {
                        Button("Cancel", StopCommand);
                    }
                    else if (_review == job)
                    {
                        Button("Hide advert", HideCommand);
                    }
                    else
                    {
                        Button("Review advert", ReviewCommand(job), ButtonKind.Primary, label: $"Review {job.Title}").Disabled(Busy)
                            .Tooltip("Fetch this page directly from your device");
                    }

                    bool comparing = _comparing == job;
                    string compareLabel = comparing ? "Hide comparison" : "Compare CVs";
                    Button(compareLabel, CompareCommand(job), ButtonKind.Ghost, label: $"{compareLabel} for {job.Title}").Disabled(Busy);
                    Button("Find similar", SimilarCommand(job), ButtonKind.Ghost, label: $"Find similar to {job.Title}").Disabled(Busy);
                    string action = kept ? "Unsave" : "Save";
                    Button(action, SaveCommand(job), label: $"{action} {job.Title}").Disabled(Busy);
                    if (!kept)
                    {
                        Button("Dismiss", DismissCommand(job), ButtonKind.Ghost, label: $"Dismiss {job.Title}").Disabled(Busy);
                    }
                }

                if (_comparing == job)
                {
                    Comparison(fit);
                }

                if (_review == job)
                {
                    Text(_text.Length == 0 ? "Couldn’t read the page. Open the source and paste the advert in Tailor a CV." : _text)
                        .Wrap();
                    Button(workspace.History.Linked(job.Identity) ? "Start a separate application" : "Open in Tailor a CV", TailorCommand(job), ButtonKind.Primary).AlignSelf(Align.Start).Disabled(Busy);
                }
            }
        }

        if (_rows.Count > _visible)
        {
            Button("Show more jobs", ShowMoreCommand).AlignSelf(Align.Start);
        }

        if (_rows.Count == 0)
        {
            using (Empty(Icons.Search, Saved ? "No saved jobs" : "No new matches",
                Saved ? "Save a result to keep it here." : _screen == Screen.Inbox ? "New jobs from saved searches appear here." : "Try a broader role or a nearby location."))
            {
            }
        }
    }

    [Command]
    private void VisitApplication(ApplicationSummary app) => visit(app);

    [Command]
    private void Visit(Opportunity job)
    {
        if (!VacancyBrowser.Open(job.Url))
        {
            _problem = "Couldn’t open your browser.";
        }
    }
}
