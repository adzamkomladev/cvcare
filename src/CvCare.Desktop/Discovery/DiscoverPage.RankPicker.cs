using CvCare.Application.Discovery;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Common;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private sealed record RankChoice(CvSource Source, JobApplicationId? Id = null);
    private readonly SelectState _rankPicker = new();
    private RankChoice _rank = new(CvSource.Profile);
    private LocalCv? _rankFile;
    private SelectOption[] _rankOptions = [];
    private readonly List<RankChoice> _rankChoices = [];
    private string? _rankNote;
    private HashSet<string> _onlyProfile = [];
    private string MatchLabel => _rank.Source == CvSource.Profile ? "In your profile" :
        _rankNote is null ? "In this CV" : "In saved focus";

    private async Task RankSearchAsync(SearchSpec spec, LocalCv? file)
    {
        _rankFile = file;
        _rank = new(spec.Source, spec.ApplicationId);
        if (_rank.Id is { } id)
        {
            await LoadRankAsync(id);
        }
    }

    private async Task LoadRankAsync(JobApplicationId id)
    {
        _loading = true;
        try
        {
            await workspace.OpenAsync(id, CancellationToken.None);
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

    private HashSet<string> RankingTerms()
    {
        _rankNote = null;
        var job = workspace.History.Find(_rank.Id);
        var general = workspace.Preferences.General;
        var terms = _rank.Source switch
        {
            CvSource.Profile => _profileTerms,
            CvSource.General when general is not null => JobComparison.DocumentTerms(general),
            CvSource.Edition when job?.Edition is { } draft => JobComparison.DocumentTerms(draft),
            CvSource.Tailored when job is not null => JobComparison.DocumentTerms(Editions.Create(job.Cv, PaperStyle.Classic)),
            CvSource.Imported => _rankFile?.Terms,
            _ => null,
        };
        if (terms is null)
        {
            bool focus = _lastSearch is { } spec && spec.Source == _rank.Source && spec.ApplicationId == _rank.Id;
            _rankNote = focus ? "Using the saved career focus. Choose a CV to compare the full text."
                : "This CV is unavailable. Choose another source to resume matching.";
            terms = new HashSet<string>(JobTerms.Keywords(focus ? _lastSearch!.Focus : ""), StringComparer.OrdinalIgnoreCase);
        }

        _onlyProfile = new(_profileTerms, StringComparer.OrdinalIgnoreCase);
        _onlyProfile.ExceptWith(terms);
        BuildRankOptions();
        return terms;
    }

    private void BuildRankOptions()
    {
        _rankChoices.Clear();
        List<SelectOption> options = [];
        void Add(RankChoice choice, string name, string detail = "")
        {
            options.Add(new(name, detail));
            _rankChoices.Add(choice);
        }

        Add(new(CvSource.Profile), "Career profile");
        if (workspace.Preferences.General is not null)
        {
            Add(new(CvSource.General), "General CV");
        }

        foreach (var app in workspace.Applications)
        {
            Add(new(CvSource.Tailored, app.Id), app.Title, $"{app.Company} · {app.CreatedAt:d MMM yyyy}");
        }

        if (_rankFile is not null || _lastSearch?.Source == CvSource.Imported)
        {
            Add(new(CvSource.Imported), _rankFile?.Name ?? "Saved career focus");
        }

        RankChoice selected = _rank.Source == CvSource.Edition ? new(CvSource.Tailored, _rank.Id) : _rank;
        if (!_rankChoices.Contains(selected))
        {
            Add(selected, "Unavailable CV");
        }

        _rankPicker.Selected = _rankChoices.IndexOf(selected);
        _rankOptions = [.. options, new SelectOption("Choose file…")];
    }

    private void RankPicker()
    {
        Text("Rank against").Small().Bold();
        Select(_rankPicker, _rankOptions, RankByCommand, label: "Rank against").Width(210).MinHeight(36).Disabled(Busy);
        if (workspace.History.Find(_rank.Id)?.Edition is not null)
        {
            Checkbox("Rank saved edits", _rank.Source == CvSource.Edition, RankEditsCommand).Disabled(Busy);
        }
    }

    private void RankNote()
    {
        if (_rankNote is not null)
        {
            Text(_rankNote).Small().Muted().Wrap();
        }
    }

    private void TermHints(JobComparison match)
    {
        if (_onlyProfile.Count > 0 && _rankNote is null)
        {
            var extra = match.Signals.TermsFound.Where(_onlyProfile.Contains).Take(5).ToArray();
            if (extra.Length > 0)
            {
                Text($"In profile only · {string.Join(", ", extra)}").Small().Wrap();
            }
        }

        var missing = match.Missing.Where(word => !_onlyProfile.Contains(word) || _rankNote is not null).Take(4).ToArray();
        if (missing.Length > 0)
        {
            Text($"Check · {string.Join(", ", missing)}").Small().Wrap();
        }
    }

    [Command]
    private void RankEdits()
    {
        _rank = new(_rank.Source == CvSource.Edition ? CvSource.Tailored : CvSource.Edition, _rank.Id);
        _listed = null;
    }

    [Command]
    private async void RankBy()
    {
        if (_rankPicker.Selected == _rankChoices.Count)
        {
            BuildRankOptions();
            FileDialogResult answer = await ShowFileDialog(new FileDialog { Kind = FileDialogKind.Open });
            if (!Busy && answer.Path is { } path)
            {
                ReadCv(path, rank: true);
            }

            return;
        }

        var choice = _rankChoices[_rankPicker.Selected];
        if (choice.Id is { } id)
        {
            await LoadRankAsync(id);
        }

        _rank = choice;
        _listed = null;
    }

    private void RankFile(LocalCv file)
    {
        _rankFile = file;
        _rank = new(CvSource.Imported);
        _listed = null;
    }
}
