using CvCare.Application.Ports;
using CvCare.Desktop.Components;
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
        if (_draftReview is not null)
        {
            ShowShortlistReview(_draftReview);
            return;
        }
        var prefs = workspace.Preferences;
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

        if (Saved && _selecting)
        {
            ChooseSources();
            return;
        }
        if (Saved && _report is not null)
        {
            Text(_report).Small().Muted().Wrap();
        }

        var jobs = _screen switch
        {
            Screen.Saved => _spotlight ?? Filtered,
            Screen.Inbox => Data.Inbox,
            _ => _results!.Jobs,
        };
        RefreshRows(prefs, jobs);
        if (_assessing is not null && _rows.FirstOrDefault(r => r.Match.Job.Identity == _assessing) is { } selected)
        {
            ReviewJob(selected);
            return;
        }
        if (_comparisonMode)
        {
            ComparisonView();
            return;
        }
        if (_screen == Screen.Results && _results is { } results)
        {
            Refinement(results);
            if (results.Partial)
            {
                Banner(NoticeKind.Warning, "Some sources were unavailable or could not be verified. Results may be incomplete.");
            }
        }

        Ranking();
        if (_rows.Count > 0)
        {
            using (Sheet("jobs", 18).Role(Role.List).Label("Job listings"))
            {
                foreach (var (index, row) in _rows.Take(_visible).Index())
                {
                    if (index > 0)
                    {
                        Rule();
                    }

                    JobRow(row);
                }
            }
        }

        if (_rows.Count > _visible)
        {
            Button("Show more jobs", ShowMoreCommand).AlignSelf(Align.Start);
        }

        if (_rows.Count == 0 && _hideConflicts)
        {
            Text("No matches in this view. Clear Hide conflicts to show every job.").Muted().Wrap();
        }
        else if (_rows.Count == 0 && Saved && _filter.Selected != 0)
        {
            Text("No saved jobs in this view.").Muted();
            Button("Show all saved jobs", ShowCommand(Screen.Saved), ButtonKind.Link).AlignSelf(Align.Start);
        }
        else if (_rows.Count == 0)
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
