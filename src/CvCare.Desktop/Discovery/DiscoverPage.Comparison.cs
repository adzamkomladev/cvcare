using CvCare.Application.Discovery;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Common;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private Opportunity? _comparing;
    private readonly SelectState _against = new();
    private IReadOnlyList<ApplicationSummary>? _choicesFrom;
    private SelectOption[] _choices = [];
    private readonly HashSet<JobApplicationId> _included = [];
    private readonly Dictionary<string, HashSet<string>> _files = [];
    private readonly List<(string Label, string[] Words)> _comparison = [];
    private JobComparison? _comparisonFor;

    [Command]
    private async void Compare(Opportunity job)
    {
        CloseDetails();
        Hide();
        _comparing = _comparing == job ? null : job;
        _comparisonFor = null;
        if (_comparing is not null && _screen == Screen.Results && _lastSearch?.ApplicationId is { } id)
        {
            await IncludeAsync(id);
        }
    }

    private void Comparison(JobComparison match)
    {
        if (_choicesFrom != workspace.Applications)
        {
            _choicesFrom = workspace.Applications;
            _choices = [new("Add a tailored CV"),
                .. _choicesFrom.Select(a => new SelectOption(a.Title, $"{a.Company} · {a.CreatedAt:yyyy-MM-dd}"))];
            _against.Selected = 0;
            _comparisonFor = null;
        }

        if (!ReferenceEquals(_comparisonFor, match))
        {
            CompareDocuments(match);
        }

        Rule();
        using (Row().Gap(8).ItemsCenter())
        {
            Text("CV comparison").Bold().Wrap().Grow();
            Button(Icons.Close, CompareCommand(match.Job), ButtonKind.Ghost, label: "Hide comparison").Tooltip("Hide comparison");
        }
        Text("Shared terms only. This comparison stays on this device and cannot establish eligibility.").Small().Muted().Wrap();
        foreach (var (index, (label, words)) in _comparison.Index())
        {
            using (Column(id: index).Gap(3))
            {
                Text($"{label} · {words.Length} of {match.Signals.TermsFound.Length} terms").Bold().Wrap();
                string summary = words.Length == 0 ? "No overlap found" : string.Join(", ", words.Take(12));
                Text(summary).Small().Muted().Wrap();
            }
        }

        using (Row().Gap(8).WrapItems().ItemsCenter())
        {
            if (_choices.Length > 1)
            {
                Select(_against, _choices, AddComparisonCommand, label: "Add a tailored CV").Width(220).MinHeight(38).Disabled(Busy);
            }

            Button("Compare a file", CompareFileCommand).Disabled(Busy);
            if (_included.Count > 0 || _files.Count > 0)
            {
                Button("Clear added CVs", ClearComparisonCommand, ButtonKind.Ghost).Disabled(Busy);
            }
        }
    }

    private void CompareDocuments(JobComparison match)
    {
        _comparisonFor = match;
        _comparison.Clear();
        _comparison.Add(("Career profile", [.. match.Signals.TermsFound.Where(_profileTerms.Contains)]));
        if (workspace.Preferences.General is { } general)
        {
            _comparison.Add(("General CV", match.Compare(general)));
        }

        if (_rank.Source == CvSource.Imported && _rankFile is { } selected)
        {
            _comparison.Add((selected.Name, [.. match.Signals.TermsFound.Where(selected.Terms.Contains)]));
        }
        else if (_screen == Screen.Results && _lastSearch is { Source: CvSource.Imported } spec)
        {
            var file = _lastFile ?? new LocalCv("Saved career focus", new HashSet<string>(
                JobTerms.Keywords(spec.Focus), StringComparer.OrdinalIgnoreCase), []);
            _comparison.Add((file.Name, [.. match.Signals.TermsFound.Where(file.Terms.Contains)]));
        }

        foreach (var id in _included)
        {
            if (workspace.History.Find(id) is not { } job)
            {
                continue;
            }

            var summary = ApplicationSummary.From(job);
            string label = $"{summary.Title} · {summary.Company}";
            _comparison.Add(($"{label} · Checked", match.Compare(Editions.Create(job.Cv, PaperStyle.Classic))));
            if (job.Edition is { } edited)
            {
                _comparison.Add(($"{label} · Saved edits", match.Compare(edited)));
            }
        }

        foreach (var (name, words) in _files)
        {
            _comparison.Add((name, [.. match.Signals.TermsFound.Where(words.Contains)]));
        }

        _comparison.Sort((left, right) => right.Words.Length.CompareTo(left.Words.Length));
    }

    [Command]
    private async void AddComparison()
    {
        int index = _against.Selected - 1;
        _against.Selected = 0;
        if (_choicesFrom is { } choices && index >= 0 && index < choices.Count)
        {
            await IncludeAsync(choices[index].Id);
        }
    }

    private async Task IncludeAsync(JobApplicationId id)
    {
        _loading = true;
        try
        {
            await workspace.OpenAsync(id, CancellationToken.None);
            _included.Add(id);
            _comparisonFor = null;
        }
        catch (StorageException error)
        {
            _problem = error.Message;
        }
        finally
        {
            _loading = false;
        }
    }

    [Command]
    private async void CompareFile()
    {
        FileDialogResult answer = await ShowFileDialog(new FileDialog { Kind = FileDialogKind.Open });
        if (!Busy && answer.Path is { } path)
        {
            ReadCv(path, compare: true);
        }
    }

    [Command]
    private void ClearComparison()
    {
        _files.Clear();
        _included.Clear();
        _comparisonFor = null;
    }
}
