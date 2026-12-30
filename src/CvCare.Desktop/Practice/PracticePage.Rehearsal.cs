using CvCare.Desktop.Look;
using CvCare.Domain.Applications;
using CvCare.Domain.Practice;

namespace CvCare.Desktop.Practice;

internal sealed partial class PracticePage
{
    private void Brief()
    {
        using (Sheet("setup", 12))
        {
            using (Row().Gap(16).WrapItems().ItemsCenter())
            {
                using (Column().MinWidth(180).Grow().Gap(6))
                {
                    Text("Practise with").Small().Bold();
                    Select(_version, _options, SelectCopyCommand, label: "Practice CV").MinHeight(38).FillWidth();
                }

                using (Column().MinWidth(180).Grow().Gap(6))
                {
                    Text("Interview focus").Small().Bold();
                    Select(_focus, Focuses, ChangeFocusCommand, label: "Interview focus").MinHeight(38).FillWidth();
                }
            }

            Text(VersionHint()).Muted().Wrap();
            using (Row().WrapItems().ItemsCenter().Gap(10))
            {
                Button("Start offline", BeginCommand, ButtonKind.Primary).Disabled(_brief is null);
                Button("Preview AI questions", PreviewCommand(false)).Disabled(_brief?.Priorities.Count is not > 0);
            }

            Text("Five questions. Speak aloud or type your answers. No audio is recorded.").Small().Muted().Wrap();
        }

        if (_brief is { } brief)
        {
            Heading("What the employer asks for", brief.Priorities.Count == 0
                ? "No advert excerpt is available. You can still practise general questions offline." : null);
            foreach ((int index, Priority item) in brief.Priorities.Index())
            {
                using (Column(id: index).Gap(7))
                {
                    Evidence(item);
                }
            }
        }
    }

    private string VersionHint()
    {
        if (_brief?.Copy == PracticeCopy.Advert)
        {
            return "Only the advert will be used.";
        }

        if (_brief?.Copy == PracticeCopy.Sent && job.Sent is { } sent)
        {
            return $"{sent.Label} · Recorded {sent.Recorded.LocalDateTime:d MMM yyyy}. Later edits are separate.";
        }

        return job.Status == ApplicationStatus.Draft ? $"Practice before applying · Draft saved {job.CreatedAt.LocalDateTime:d MMM yyyy}"
            : _brief is null ? $"Sent version · {job.Sent?.Label ?? "Unconfirmed"}. Choose a substitute CV or the advert."
            : "Substitute for practice. This may differ from what you sent.";
    }

    private void Evidence(Priority item)
    {
        if (item.Advert.Length > 0)
        {
            Text(item.Advert).Bold().Wrap();
        }

        if (_brief?.Copy == PracticeCopy.Advert)
        {
            return;
        }

        if (item.Wording is { } line)
        {
            Detail(item.Edited ? "CV edit" : "On this CV", line);
        }

        if (item.Original is { } fact)
        {
            Detail("Original fact", fact.Text);
        }
        else
        {
            Text("No original fact linked. Think of a related example or what you’d need to learn.").Small().Muted().Wrap();
        }

        if (item.Current is { } current)
        {
            Detail("Current profile", current);
        }
    }

    private void Detail(string label, string value)
    {
        using (Row(id: label).Gap(8).Direction(Below(740) ? Axis.Column : Axis.Row))
        {
            Text(label).Small().Muted().Width(122);
            Text(value).Wrap().Share(!Below(740));
        }
    }

    private void Question()
    {
        var question = _questions[_index];
        using (Sheet("answer", 12))
        {
            Text(question.Question).AsHeading().Wrap();
            Text($"Question {_index + 1} of 5 · {question.Label} · {(_ai ? "AI practice prompt" : "Offline")}").Muted().Wrap();
            if (question.Reference is { } reference)
            {
                Text(reference).Small().Muted().Wrap();
            }

            TextField(_answers[_index], "Type a practice answer or rehearse aloud", id: "answer-text", label: "Your answer")
                .Height(120).FillWidth().OnChange(TypedCommand);
            Text("Set the situation, explain your task, describe your action and finish with the result.").Small().Muted().Wrap();
            using (Row().Gap(8).WrapItems().ItemsCenter())
            {
                Button(_reviewing ? "Back to recap" : _index == 4 ? "Finish practice" : "Next question", NextCommand(false), ButtonKind.Primary);
                Button("Skip", NextCommand(true), ButtonKind.Ghost);
                Button(_evidence ? "Hide evidence" : "Show evidence", RevealCommand);
                Button("Try again", RetryCommand).Tooltip("Clear this answer to start again").Disabled(_answers[_index].Value.Length == 0);
            }
        }

        CoachingOptions();
        if (_evidence)
        {
            Evidence(question.Evidence);
        }
    }

    [Command]
    private void Typed()
    {
        _feedback = null;
        _warnings = null;
    }

    [Command]
    private void ChangeFocus() { }

    [Command]
    private void Begin() => BeginWith(Rehearsal.Questions(_brief!, (InterviewFocus)_focus.Selected));

    private void BeginWith(IReadOnlyList<PracticeQuestion> questions)
    {
        _questions = questions;
        Revisit(0);
    }

    [Command]
    private void Reveal() => _evidence = !_evidence;

    [Command]
    private void Retry()
    {
        _answers[_index].Value = "";
        Typed();
        Focus("answer-text");
    }

    [Command]
    private void Next(bool skipped)
    {
        _skipped[_index] = skipped;
        if (_index == 4 || _reviewing)
        {
            _screen = Screen.Recap;
            _reviewing = false;
        }
        else
        {
            Revisit(_index + 1);
        }
    }

    [Command]
    private void Revisit(int index)
    {
        _reviewing = _screen == Screen.Recap;
        _screen = Screen.Question;
        _index = index;
        _evidence = false;
        Typed();
    }
}
