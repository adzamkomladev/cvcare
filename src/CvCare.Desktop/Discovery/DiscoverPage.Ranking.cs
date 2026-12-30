using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private static readonly SelectOption[] Orders =
    [
        new("Recommended"), new("Most shared terms"), new("Closing soon"), new("Original order"),
    ];

    private readonly SelectState _order = new();
    private readonly Dictionary<string, JobSignals> _read = [];
    private readonly List<Listing> _rows = [];
    private Preferences? _listed;
    private IReadOnlyList<Opportunity>? _jobs;
    private CareerProfile? _compared;
    private HashSet<string> _profileTerms = [];
    private IReadOnlyList<ApplicationSummary>? _rankedApplications;
    private DateOnly _today;
    private bool _insights;
    private bool _reviewedOnly;
    private (string Term, int Count)[] _gaps = [];
    private int _analysed;

    private void RefreshRows(Preferences prefs, IReadOnlyList<Opportunity> jobs)
    {
        var today = DateOnly.FromDateTime(_session.Now.LocalDateTime);
        if (_rankedApplications == workspace.Applications && _today == today && ReferenceEquals(_compared, workspace.Profile)
            && ReferenceEquals(_listed, prefs) && ReferenceEquals(_jobs, jobs))
        {
            return;
        }

        _today = today;
        _listed = prefs;
        _jobs = jobs;
        _rankedApplications = workspace.Applications;
        if (!ReferenceEquals(_compared, workspace.Profile))
        {
            _compared = workspace.Profile;
            _profileTerms = JobComparison.ProfileTerms(FactBook.From(_compared));
        }
        _rows.Clear();
        var words = RankingTerms();
        HashSet<string> saved = [.. prefs.SavedJobs.Select(job => job.Identity)];
        HashSet<string> dismissed = [.. prefs.DismissedJobs];
        List<JobComparison> matches = [];
        foreach (var job in jobs)
        {
            if (job is { Usable: true } && !dismissed.Contains(job.Identity))
            {
                var signals = _read.GetValueOrDefault(job.Identity) ?? JobSignals.Read(job);
                matches.Add(JobComparison.Assess(job, signals, words, Data.Deprioritised));
            }
        }

        foreach (var item in JobComparison.Sort(matches, (JobOrder)_order.Selected, today))
        {
            _rows.Add(Describe(item, saved));
        }

        RefreshGaps();
    }

    private void RecordReview(Opportunity job)
    {
        if (_text.Length > 0)
        {
            if (_read.Count >= 100 && !_read.ContainsKey(job.Identity))
            {
                _read.Remove(_read.Keys.First());
            }

            _read[job.Identity] = JobSignals.Read(job, _text);
            if (workspace.Preferences.SavedJobs.FirstOrDefault(j => j.Identity == job.Identity) is { } kept)
            {
                Opportunity updated = WithDeadline(kept);
                if (updated != kept)
                {
                    if (Saved)
                    {
                        _review = updated;
                    }

                    Change(p => p with { SavedJobs = [.. p.SavedJobs.Select(j => j == kept ? updated : j)] });
                }
            }
            _listed = null;
        }
    }

    private void RefreshGaps()
    {
        var set = _rows.Select(r => r.Match).Where(m => !_reviewedOnly || m.Signals.Reviewed).ToArray();
        _analysed = set.Length;
        _gaps = [.. JobComparison.Gaps(set)];
    }

    private void Ranking()
    {
        if (_rows.Count == 0 && Data.Deprioritised.Count == 0)
        {
            return;
        }

        using (Row().Gap(8).WrapItems().ItemsCenter())
        {
            RankPicker();
            using (Row().Gap(8).ItemsCenter().Direction(Below(450) ? Axis.Column : Axis.Row))
            {
                Text("Sort by").Small().Bold();
                Select(_order, Orders, SortJobsCommand, label: "Sort jobs").Width(190).MinHeight(36);
            }
            Button(_insights ? "Hide insights" : "Skills & preferences", InsightsCommand, ButtonKind.Ghost);
        }

        RankNote();
        if (!_insights)
        {
            return;
        }

        using (Sheet("insights", 10))
        {
            Heading("Skills to check", "Terms absent from the selected source that appear in at least two listings. Check each advert before drawing conclusions.");
            Checkbox("Only adverts reviewed this session", _reviewedOnly, ReviewedOnlyCommand);
            Text($"{_analysed} listings in this view · each vacancy counts once").Small().Muted().Wrap();
            if (_gaps.Length == 0)
            {
                Text("No repeated gaps found in these listings.").Wrap();
            }

            foreach (var (term, count) in _gaps)
            {
                using (Row(id: term).Gap(10))
                {
                    Text(term).Grow().Bold().Wrap();
                    Text($"{count} jobs").Small().Muted();
                }
            }

            Rule();
            Heading("Ranking preferences", "Recommended prioritises shared terms and deadlines within seven days. Dismiss a job to choose terms to move lower.");
            using (Row().Gap(6).WrapItems())
            {
                foreach (string term in Data.Deprioritised)
                {
                    Button($"Remove {term}", ForgetCommand(term), id: term).Disabled(Busy);
                }
            }
        }
    }

    private void TimingHint(JobComparison match)
    {
        if (match.Signals.Deadline is { } date)
        {
            string due = (date.DayNumber - _today.DayNumber) switch
            {
                < 0 => "Deadline passed",
                0 => "Closes today",
                1 => "Closes tomorrow",
                _ => "Closes",
            };
            string source = match.Signals.Reviewed ? "Advert" : match.Job.DateSource;
            Text($"{due} · {date:d MMM yyyy} · {source}").Small().Bold().Wrap();
        }

        if (match.Downranked is { } term && _order.Selected == 0)
        {
            Text($"Lower priority · {term}").Small().Muted().Wrap();
        }
    }

    [Command]
    private void SortJobs() => _listed = null;

    [Command]
    private void Insights() => _insights = !_insights;

    [Command]
    private void ReviewedOnly()
    {
        _reviewedOnly = !_reviewedOnly;
        RefreshGaps();
    }

    [Command]
    private void Forget(string term) => Change(p => p with { Discovery = p.Discovery.ForgetPreference(term) });
}
