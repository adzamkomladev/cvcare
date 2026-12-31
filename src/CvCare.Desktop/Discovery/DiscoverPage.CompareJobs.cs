using CvCare.Desktop.Look;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private readonly List<string> _chosenJobs = [];
    private bool _comparisonMode;
    private bool _choosing;
    private bool _differences;
    private string? _favourite;
    private Listing[] _columns = [];
    private readonly List<(string Label, string[] Values)> _matrix = [];

    [Command]
    private void ChooseComparison()
    {
        FilterJobs();
        _filter.Selected = 0;
        _hideConflicts = false;
        _listed = null;
        _comparisonMode = _choosing = true;
        _chosenJobs.Clear();
        _favourite = null;
        _differences = false;
    }

    [Command]
    private void ChangeSelection() => _choosing = true;

    [Command]
    private void MakeComparison()
    {
        _choosing = false;
        _listed = null;
    }

    [Command]
    private void MarkJob(Opportunity job)
    {
        if (!_chosenJobs.Remove(job.Identity) && _chosenJobs.Count < 4)
        {
            _chosenJobs.Add(job.Identity);
        }
        if (_favourite == job.Identity)
        {
            _favourite = null;
        }
    }

    [Command]
    private void DifferencesOnly() => _differences = !_differences;

    [Command]
    private void Favour(Opportunity job) => _favourite = _favourite == job.Identity ? null : job.Identity;

    [Command]
    private void RemoveColumn(Opportunity job)
    {
        MarkJob(job);
        _choosing = _chosenJobs.Count < 2;
        _listed = null;
    }

    private void ComparisonView()
    {
        if (_choosing || _columns.Length < 2)
        {
            SelectJobs();
            return;
        }

        using (Row().ItemsCenter().WrapItems().Gap(12))
        {
            Button("Back to jobs", FilterJobsCommand, ButtonKind.Ghost).Disabled(Busy);
            RankPicker();
            PreferencePicker();
        }
        RankNote();
        using (Sheet("job-comparison", 12))
        {
            using (Row().ItemsCenter().WrapItems().Gap(12))
            {
                Text("Compare jobs").AsHeading().Grow();
                Checkbox("Differences only", _differences, DifferencesOnlyCommand);
                Button("Review with AI", PreviewShortlistCommand, ButtonKind.Link).Disabled(Busy);
                Button("Change jobs", ChangeSelectionCommand, ButtonKind.Ghost).Disabled(Busy);
            }
            bool stacked = Below(825) || _columns.Length > 2 && Below(1110)
                || CurrentUi.TextScale > 1.15f || _columns.Length == 4 && Below(1260);
            if (stacked)
            {
                foreach (var (index, row) in _columns.Index())
                {
                    using (Column(id: row.Match.Job.Identity).Gap(9))
                    {
                        Rule();
                        Text(row.Match.Job.Title).Bold().Wrap();
                        foreach (var (label, values) in _matrix)
                        {
                            if (!_differences || Different(values))
                            {
                                using (Row(id: label).Gap(10).WrapItems())
                                {
                                    Text(label).Small().Muted().Width(128).Wrap();
                                    Text(values[index]).Grow().Wrap();
                                }
                            }
                        }
                        CompareActions(row);
                    }
                }
            }
            else
            {
                ComparisonGrid();
            }
        }
    }

    private void SelectJobs()
    {
        using (Sheet("choose-jobs", 14))
        {
            Heading("Compare jobs", "Choose two to four saved jobs. Linked sources count once. Comparison runs locally.");
            using (Row().Gap(8).WrapItems())
            {
                Button($"Compare selected ({_chosenJobs.Count})", MakeComparisonCommand, ButtonKind.Primary, label: "Compare selected")
                    .Disabled(Busy || _chosenJobs.Count < 2);
                Button("Cancel", FilterJobsCommand, ButtonKind.Ghost);
            }

            foreach (var row in _rows.Take(_visible))
            {
                var job = row.Match.Job;
                using (Column(id: job.Identity).Gap(3))
                {
                    bool checkedJob = _chosenJobs.Contains(job.Identity);
                    Checkbox(job.Title, checkedJob, MarkJobCommand(job)).Disabled(Busy || !checkedJob && _chosenJobs.Count == 4);
                    Text($"{row.Host} · {row.Assessment.Next}").Small().Muted().Wrap();
                }
            }
            if (_rows.Count > _visible)
            {
                Button("Show more jobs", ShowMoreCommand).AlignSelf(Align.Start);
            }
        }
    }

    private void CompareActions(Listing row)
    {
        var job = row.Match.Job;
        using (Row().WrapItems().ItemsCenter().Gap(5))
        {
            Button("Inspect", AssessJobCommand(job), label: $"Inspect {job.Title}").Disabled(Busy);
            Button(_favourite == job.Identity ? "First choice" : "Prefer", FavourCommand(job), ButtonKind.Link,
                label: $"Prefer {job.Title}").Tooltip("Mark your first choice for this comparison");
            Button(Icons.Close, RemoveColumnCommand(job), ButtonKind.Ghost, label: $"Remove {job.Title}").Tooltip("Remove from comparison");
        }
    }
}
