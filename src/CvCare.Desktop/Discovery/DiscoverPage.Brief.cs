using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private ChangeBrief? _brief;
    private ChangeNotes? _notes;
    private readonly HashSet<int> _omitted = [];
    private string? _briefProblem;
    private bool _previewing;
    private AdvertCheck? _forCheck;
    private HashSet<string>? _forTerms;
    private readonly SelectState _adviser = new();
    private Connection[] _connections = [];
    private SelectOption[] _models = [];

    private void ResetBrief()
    {
        _previewing = false;
        _brief = null;
        _notes = null;
        _briefProblem = null;
        _omitted.Clear();
    }

    private void BriefControl(AdvertCheck check)
    {
        if (_rankNote is not null)
        {
            ResetBrief();
            return;
        }
        if (_brief is null || _forCheck != check || _forTerms != _rankTerms)
        {
            ResetBrief();
            _forCheck = check;
            _forTerms = _rankTerms;
            _brief = new(check, _rankTerms);
        }
        if (!_brief.Ready)
        {
            return;
        }
        if (!_previewing)
        {
            Button("What changed for my CV?", PreviewBriefCommand, ButtonKind.Link)
                .AlignSelf(Align.Start).Disabled(Busy).Tooltip("Preview a one-time AI review");
            return;
        }

        using (Row().Gap(8).ItemsCenter().WrapItems())
        {
            Text("Review changed requirements").Bold().Grow().Wrap();
            Button("Close review", ResetReviewCommand, ButtonKind.Ghost).Disabled(Busy);
        }
        if (_notes is not null)
        {
            foreach (var note in _notes.Items)
            {
                using (Column(id: note.Requirement).Gap(5))
                {
                    Text(note.Term).Bold();
                    if (note.Earlier is not null)
                    {
                        Text($"Previously · {note.Earlier}").Small().Muted().Wrap();
                    }
                    Text($"Now · {note.Requirement}").Wrap();
                    Text(note.Shared ? "Also in the selected source. Does your example demonstrate this requirement?"
                        : "Check your evidence for this requirement before including it.").Small().Wrap();
                }
            }
            return;
        }

        if (_connections.Length == 0)
        {
            Text("Choose a provider in Settings to request an AI review.").Small().Wrap();
            return;
        }

        ReviewConnection();
        foreach (var (index, field) in _brief.Fields.Index())
        {
            using (Column(id: index).Gap(3))
            {
                Checkbox(field.Label, !_omitted.Contains(index), OmitCommand(index)).Disabled(Busy);
                Text(field.Text).Small().Wrap();
            }
        }
        if (_briefProblem is not null)
        {
            Text(_briefProblem).Wrap();
        }
        if (_work is not null)
        {
            Button("Cancel review", StopCommand).AlignSelf(Align.Start);
        }
        else
        {
            Button("Send once", SendBriefCommand, ButtonKind.Primary).AlignSelf(Align.Start)
                .Disabled(Busy || !_brief.Fields.Where((f, i) => !_omitted.Contains(i)).Any(f => f.Tag == "now"));
        }
    }

    [Command]
    private void PreviewBrief()
    {
        _previewing = true;
        PrepareModels();
    }

    private void ReviewConnection()
    {
        Select(_adviser, _models, ModelChangedCommand, label: "Review with").MinHeight(36).FillWidth().Disabled(Busy);
        var connection = _connections[_adviser.Selected];
        string target = connection.Custom ? connection.Endpoint
            : connection.Provider == Provider.Claude ? services.Providers.ClaudeGateway?.AbsoluteUri ?? "Anthropic"
            : connection.Provider.ToString();
        Text($"Only checked text goes to {target}. One request uses your plan or provider billing. Your CV stays unchanged.").Small().Wrap();
    }

    private void PrepareModels()
    {
        var prefs = workspace.Preferences;
        RefreshProviders();
        var choices = prefs.OtherProviders.Prepend(prefs.Connection);
        if (_available.Length > 0)
        {
            choices = choices.Append(SelectedConnection);
        }

        _connections = [.. choices.Where(c => c.Provider != Provider.Offline && c.Valid).DistinctBy(c => c.Provider)];
        _models = [.. _connections.Select(c => new SelectOption($"{c.Provider} · {c.Model}"))];
        _adviser.Selected = 0;
    }

    [Command]
    private void Omit(int index)
    {
        if (!_omitted.Add(index))
        {
            _omitted.Remove(index);
        }
    }

    [Command]
    private void ModelChanged() => _briefProblem = null;

    [Command]
    private void ResetReview() => ResetBrief();

    [Command]
    private async void SendBrief()
    {
        if (Busy || _brief is null)
        {
            return;
        }
        using CancellationTokenSource work = new();
        _work = work;
        _briefProblem = null;
        try
        {
            var result = await _brief.AskAsync(services.Providers, _connections[_adviser.Selected], _omitted, work.Token);
            if (result is ChangeNotes notes)
            {
                _notes = notes;
            }
            else if (result is AiFailure failure)
            {
                _briefProblem = failure.Message;
            }
        }
        catch (OperationCanceledException) when (work.IsCancellationRequested)
        {
            _briefProblem = "Review cancelled.";
        }
        finally
        {
            _work = null;
        }
    }
}
