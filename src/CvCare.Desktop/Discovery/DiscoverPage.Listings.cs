using System.Diagnostics;
using CvCare.Application.Ports;
using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private readonly Dictionary<Opportunity, Fit> _matches = [];
    private CareerProfile? _compared;
    private FactBook? _book;
    private EvidenceIndex? _index;
    private string? _dismissed;
    private Opportunity? _checking;
    private Opportunity? _review;
    private string _text = "";
    private int _visible = 10;
    private Preferences? _listed;
    private IReadOnlyList<Opportunity>? _jobs;
    private readonly List<(Opportunity Job, string Host, bool Kept)> _rows = [];

    [Command]
    private void ShowMore() => _visible += 10;

    private void RefreshRows(Preferences prefs, IReadOnlyList<Opportunity> jobs)
    {
        if (ReferenceEquals(_listed, prefs) && ReferenceEquals(_jobs, jobs))
        {
            return;
        }

        _listed = prefs;
        _jobs = jobs;
        _rows.Clear();
        HashSet<string> saved = [.. prefs.SavedJobs.Select(job => job.Identity)];
        HashSet<string> dismissed = [.. prefs.DismissedJobs];
        foreach (var job in jobs)
        {
            if (job is { Usable: true } && !dismissed.Contains(job.Identity))
            {
                _rows.Add((job, Opportunity.Link(job.Url)!.IdnHost, saved.Contains(job.Identity)));
            }
        }
    }

    private void Listings()
    {
        if (_compared != workspace.Profile)
        {
            _matches.Clear();
            _compared = workspace.Profile;
            _book = FactBook.From(_compared);
            _index = new EvidenceIndex(_book);
        }

        Preferences prefs = workspace.Preferences;
        if (_screen == Screen.Results && _results is { } results)
        {
            Refinement();
            Text($"{results.Jobs.Count} sources · {results.Searches} searches · {results.InputTokens} input and {results.OutputTokens} output tokens")
                .Small().Muted().Wrap();
            if (results.Partial)
            {
                Banner(NoticeKind.Warning, "Some sources were unavailable or could not be verified. Results may be incomplete.");
            }
        }

        if (!Saved && _dismissed is not null)
        {
            using (Row().Gap(8).ItemsCenter())
            {
                Text("Job dismissed").Small().Muted();
                Button("Undo", UndoCommand).Disabled(Busy);
            }
        }

        var jobs = _screen switch
        {
            Screen.Saved => prefs.SavedJobs,
            Screen.Inbox => Data.Inbox,
            _ => _results!.Jobs,
        };
        RefreshRows(prefs, jobs);
        foreach (var (job, host, kept) in _rows.Take(_visible))
        {
            using (Sheet(job.Url, 10))
            {
                Heading(job.Title);
                Text(job.Excerpt).Wrap();
                if (!_matches.TryGetValue(job, out Fit? fit))
                {
                    _matches[job] = fit = Fit.Compare(job.Excerpt, _book!, _index!);
                }

                if (fit.Shared.Length > 0)
                {
                    Text($"In your profile · {string.Join(", ", fit.Shared)}").TextColor(Colors.Success).Small().Wrap();
                }
                else
                {
                    Text("No matching terms in your profile for this excerpt.").Small().Muted().Wrap();
                }

                if (fit.Check.Length > 0)
                {
                    Text($"Not found in your profile · {string.Join(", ", fit.Check)}").Small().Wrap();
                }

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

                    Button("Find similar", SimilarCommand(job), ButtonKind.Ghost, label: $"Find similar to {job.Title}").Disabled(Busy);
                    string action = kept ? "Unsave" : "Save";
                    Button(action, SaveCommand(job), label: $"{action} {job.Title}").Disabled(Busy);
                    if (!kept)
                    {
                        Button("Dismiss", DismissCommand(job), ButtonKind.Ghost, label: $"Dismiss {job.Title}").Disabled(Busy);
                    }
                }

                if (_review == job)
                {
                    Text(_text.Length == 0 ? "Couldn’t read the page. Open the source and paste the advert in Tailor a CV." : _text)
                        .Wrap();
                    Button("Open in Tailor a CV", TailorCommand(job), ButtonKind.Primary).AlignSelf(Align.Start).Disabled(Busy);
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
    private void Visit(Opportunity job)
    {
        if (Opportunity.Link(job.Url) is { } uri)
        {
            try
            {
                using var browser = Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                _problem = "Couldn’t open your browser.";
            }
        }
    }
}
