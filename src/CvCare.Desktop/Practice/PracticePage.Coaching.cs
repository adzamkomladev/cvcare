using CvCare.Application.Ai;
using CvCare.Application.Practice;
using CvCare.Desktop.Components;
using CvCare.Domain.Practice;

namespace CvCare.Desktop.Practice;

internal sealed partial class PracticePage
{
    private readonly CoachSession _coach = new(services.Providers);
    private readonly SelectState _provider = new() { Selected = (int)workspace.Preferences.Connection.Provider };
    private CoachDraft? _draft;
    private TextEditor[] _fields = [];
    private CancellationTokenSource? _sending;
    private Coaching? _feedback;
    private string[]? _warnings;
    private bool _ai;
    private string? _problem;

    private Connection Selected => workspace.Preferences.ForProvider((Provider)_provider.Selected);

    private void CoachingOptions()
    {
        using (Row().Gap(12).ItemsCenter().WrapItems())
        {
            Button("Review this answer", PreviewCommand(true))
                .Disabled(_coach.Reviews == 0 || _coach.Remaining == 0 || string.IsNullOrWhiteSpace(_answers[_index].Value));
            int attempts = Math.Min(_coach.Reviews, _coach.Remaining);
            Text($"{attempts} AI {(attempts == 1 ? "review" : "reviews")} left · Preview before sending").Small().Muted().Wrap();
        }

        if (_feedback is { } feedback)
        {
            Heading("AI coaching", "Check suggestions against your own experience.");
            Text($"“{feedback.AnswerExcerpt}”").Wrap();
            Text(feedback.Advice).Wrap();
            Text(feedback.Reference).Small().Muted().Wrap();
            Text(feedback.FollowUp).Bold().Wrap();
        }

        if (_evidence && _answers[_index].Value.Trim() is { Length: > 0 } answer)
        {
            _warnings ??= [.. AnswerReview.Compare(InterviewBrief.Excerpt(answer, 2400), _questions[_index].Evidence)];
            foreach (var hint in _warnings)
            {
                Text(hint).Id(hint).TextColor(Colors.Warning).Wrap();
            }
        }
    }

    private void Consent()
    {
        var draft = _draft!;
        Connection selected = Selected;
        using (Sheet("provider", 10))
        {
            Heading(draft.Review ? "Review one answer" : "Generate five questions",
                $"{draft.Focus} · {_coach.Remaining} AI attempts left, including retries");
            using (Row().Gap(10).WrapItems().ItemsCenter())
            {
                Select(_provider, ProviderChoices.Options, UpdateCommand, label: "AI provider").MinHeight(38)
                    .MinWidth(175).Disabled(_sending is not null);
                Text(selected.Provider == Provider.Offline ? "Choose a provider to use AI."
                    : !selected.Valid ? "Choose a model in AI settings." : selected.Model)
                    .Muted().Grow().Wrap();
                Button("AI settings", SettingsCommand, ButtonKind.Link).Disabled(_sending is not null);
            }

            if (selected.Custom || selected.Provider == Provider.Claude && services.Providers.ClaudeGateway is not null)
            {
                Text(selected.Custom ? selected.Endpoint : services.Providers.ClaudeGateway!.AbsoluteUri).Small().Wrap();
            }

            Text(selected.Provider switch
            {
                Provider.ChatGPT => "Uses your signed-in ChatGPT account. Plan limits may apply.",
                Provider.Offline => "Nothing will be sent until you choose a provider and confirm.",
                _ => "Your provider may charge for this request, even if you cancel.",
            }).Small().Muted().Wrap();
        }

        Heading("Text to share", "Shorten excerpts to an exact phrase or clear them to omit them. Remove sensitive details.");
        foreach ((int i, Excerpt part) in draft.Fields.Index())
        {
            using (Column(id: part.Tag).Gap(4))
            {
                Text(part.Label).Small().Bold();
                TextField(_fields[i], label: $"{part.Label} to share {i + 1}").Height(part.Tag == "answer" ? 108 : 62)
                    .FillWidth().Disabled(_sending is not null).OnChange(UpdateCommand);
            }
        }
    }

    private void SendBar()
    {
        var draft = _draft!;
        Connection selected = Selected;
        using var bar = Centred(Column().Gap(8)).PadTop(10).PadBottom(14);
        if (!draft.Ready)
        {
            Text("Keep an exact source excerpt. Reviews need a question and answer up to 2,400 characters. Remove links and emails.")
                .TextColor(Colors.Warning).Wrap();
        }

        if (_problem is not null)
        {
            Banner(NoticeKind.Warning, _problem);
        }

        using (Row().Gap(10).WrapItems().ItemsCenter())
        {
            if (_sending is null)
            {
                Button("Send once", SendCommand, ButtonKind.Primary)
                    .Disabled(!draft.Ready || !selected.Valid || selected.Provider == Provider.Offline || _coach.Remaining == 0
                        || draft.Review && _coach.Reviews == 0);
                Button("Back to practice", CancelRequestCommand);
            }
            else
            {
                Spinner(label: "Waiting for feedback");
                Button("Cancel request", CancelRequestCommand);
            }
        }
    }

    [Command]
    private void Settings() => configure(Selected.Provider == Provider.Offline ? Provider.ChatGPT : Selected.Provider);

    [Command]
    private void Preview(bool review)
    {
        _draft = new(_brief!, (InterviewFocus)_focus.Selected, review ? _questions[_index] : null,
            review ? _answers[_index].Value : "");
        _fields = [.. _draft.Fields.Select(f => new TextEditor { Multiline = true, Value = f.Text })];
        _screen = Screen.Consent;
        _problem = null;
    }

    [Command]
    private void Update()
    {
        foreach ((int i, Excerpt field) in _draft!.Fields.Index())
        {
            field.Text = _fields[i].Value;
        }
    }

    [Command]
    private async void Send()
    {
        if (_sending is not null)
        {
            return;
        }

        Update();
        using CancellationTokenSource request = new();
        _sending = request;
        _problem = null;
        try
        {
            switch (await _coach.AskAsync(Selected, _draft!, request.Token))
            {
                case InterviewQuestions questions:
                    _ai = true;
                    BeginWith(questions.Items);
                    break;
                case Coaching feedback:
                    _feedback = feedback;
                    _evidence = true;
                    _screen = Screen.Question;
                    break;
                case AiFailure failure:
                    _problem = failure.Message;
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            _problem = "Request cancelled. Your practice answers are still here.";
        }
        finally
        {
            _sending = null;
        }
    }

    public void Stop() => _sending?.Cancel();

    [Command]
    private void CancelRequest()
    {
        Stop();
        _screen = _draft!.Review ? Screen.Question : Screen.Brief;
    }
}
