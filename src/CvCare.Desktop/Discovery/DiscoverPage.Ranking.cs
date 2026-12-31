using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Desktop.Look;
using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private static readonly SelectOption[] Orders =
    [
        new("Recommended"), new("Most shared terms"), new("Closing soon"), new("Original order"), new("Best for me"),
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
            var facts = FactBook.From(_compared);
            _personalLines = [.. JobComparison.ProfileLines(facts)];
            _profileTerms = JobComparison.ProfileTerms(facts);
        }
        _rows.Clear();
        _rankTerms = RankingTerms();
        HashSet<string> saved = [.. prefs.SavedJobs.Select(job => job.Identity)];
        HashSet<string> dismissed = [.. prefs.DismissedJobs];
        List<Listing> matches = [];
        PreferenceAssessment assessment = new();
        foreach (var job in jobs)
        {
            if (job is { Usable: true } && !dismissed.Contains(job.Identity))
            {
                var kept = Kept.Find(job);
                var signals = _read.GetValueOrDefault(job.Identity) ?? JobSignals.Read(kept ?? job);
                if (kept is not null)
                {
                    signals = signals with { Deadline = AdvertCheck.WarnOn(kept, today) };
                }
                var item = Describe(JobComparison.Assess(job, signals, _rankTerms, Data.Deprioritised), saved, assessment);
                if (!_hideConflicts || item.Assessment.Conflicts == 0)
                {
                    matches.Add(item);
                }
            }
        }

        var order = (JobOrder)_order.Selected;
        if (order == JobOrder.BestForMe)
        {
            _rows.AddRange(JobAssessment.Prioritise(matches.OrderBy(m => m.Match.Downranked is not null), m => m.Assessment, today));
        }
        else
        {
            var indexed = matches.ToDictionary(m => m.Match, (IEqualityComparer<JobComparison>)ReferenceEqualityComparer.Instance);
            _rows.AddRange(JobComparison.Sort(matches.Select(m => m.Match), order, today).Select(m => indexed[m]));
        }

        if (_comparisonMode && !_choosing)
        {
            BuildMatrix();
        }
        RefreshGaps();
    }

    private HashSet<string> _rankTerms = [];

    private void RefreshGaps()
    {
        var set = _rows.Select(r => r.Match).Where(m => !_reviewedOnly || m.Signals.Reviewed)
            .DistinctBy(m => Kept.Find(m.Job)?.Group?.ToString() ?? m.Job.Identity).ToArray();
        _analysed = set.Length;
        _gaps = [.. JobComparison.Gaps(set)];
    }

    private void Ranking()
    {
        if (_rows.Count == 0 && Data.Deprioritised.Count == 0 && !_hideConflicts)
        {
            return;
        }

        using (Row().Gap(16).WrapItems().ItemsCenter())
        {
            RankPicker();
            using (Row().Gap(8).ItemsCenter())
            {
                Text("Sort by").Small().Bold();
                Select(_order, Orders, SortJobsCommand, label: "Sort jobs").Width(Below(1040) ? 166 : 190).MinHeight(36);
            }

            string label = _insights ? "Hide insights" : "Skills & preferences";
            if (Below(1080) || CurrentUi.TextScale > 1.15f)
            {
                Button(Symbols.Sliders, InsightsCommand, ButtonKind.Ghost, label: label).Tooltip(label).Expanded(_insights);
            }
            else
            {
                Button(Symbols.Sliders, label, InsightsCommand, ButtonKind.Ghost).Expanded(_insights);
            }
        }

        RankNote();
        if (ActiveProfile is not null || _insights || _hideConflicts || _order.Selected == (int)JobOrder.BestForMe)
        {
            using (Row().Gap(12).WrapItems().ItemsCenter())
            {
                PreferencePicker();
                if (ActiveProfile is not null)
                {
                    Checkbox("Hide conflicts", _hideConflicts, HideConflictsCommand);
                }
            }
        }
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
