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

    private string[] _sourceLines = [];
    private string[] _personalLines = [];

    private HashSet<string> RankingTerms()
    {
        _rankNote = null;
        var job = workspace.History.Find(_rank.Id);
        var general = workspace.Preferences.General;
        var tailored = _rank.Source == CvSource.Tailored && job is not null ? Editions.Create(job.Cv, PaperStyle.Classic) : null;
        var document = _rank.Source switch
        {
            CvSource.General => general,
            CvSource.Edition => job?.Edition,
            _ => tailored,
        };
        _sourceLines = document is not null ? [.. JobComparison.DocumentLines(document)] :
            _rank.Source == CvSource.Profile ? _personalLines : _rank.Source == CvSource.Imported ? _rankFile?.Lines ?? [] : [];
        var terms = _rank.Source switch
        {
            CvSource.Profile => _profileTerms,
            CvSource.General when general is not null => JobComparison.DocumentTerms(general),
            CvSource.Edition when job?.Edition is { } draft => JobComparison.DocumentTerms(draft),
            CvSource.Tailored when tailored is not null => JobComparison.DocumentTerms(tailored),
            CvSource.Imported => _rankFile?.Terms,
            _ => null,
        };
        if (terms is null)
        {
            bool focus = !string.IsNullOrWhiteSpace(_focusForRanking) && _rank == _originalChoice;
            _rankNote = focus ? "Using the saved career focus. Choose a CV to compare the full text."
                : "This CV is unavailable. Choose another source to resume matching.";
            terms = new HashSet<string>(JobTerms.Keywords(focus ? _focusForRanking! : ""), StringComparer.OrdinalIgnoreCase);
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

        if (_rankFile is not null || _originalChoice?.Source == CvSource.Imported)
        {
            Add(new(CvSource.Imported), _rankFile?.Name ?? (_focusForRanking is null ? "Choose file again" : "Saved career focus"));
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
        using (Row().Gap(8).ItemsCenter().Direction(Below(450) ? Axis.Column : Axis.Row))
        {
            Text("Rank against").Small().Bold();
            Select(_rankPicker, _rankOptions, RankByCommand, label: "Rank against").Width(Below(1040) ? 172 : 210).MinHeight(36).Disabled(Busy);
        }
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
