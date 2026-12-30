using CvCare.Domain.Practice;

namespace CvCare.Desktop.Practice;

internal sealed partial class PracticePage
{
    private bool _reviewing;

    private PracticeSheet SheetToSave() => new(_brief!.Copy, (InterviewFocus)_focus.Selected, workspace.LocalNow,
        [.. _questions.Select((q, i) => new PracticeNote(q.Question, _answers[i].Value, _skipped[i]))]);

    private void Recap()
    {
        int skipped = _skipped.Count(s => s);
        using (Sheet("recap", 12))
        {
            Heading($"{5 - skipped} of 5 topics covered", "Choose a topic to practise it again.");
            foreach ((int i, var question) in _questions.Index())
            {
                using (Row(id: i).ItemsCenter().Gap(8).WrapItems())
                {
                    Button(question.Label, RevisitCommand(i), ButtonKind.Link).Width(166 * CurrentUi.TextScale);
                    Text(_skipped[i] ? "Skipped" : "Covered").Width(72 * CurrentUi.TextScale).Small().Muted();
                    if (_skipped[i] || question.Evidence.Original is null)
                    {
                        Text($"Revisit · {InterviewBrief.Excerpt(question.Evidence.Advert, 76)}").Small().Wrap().Grow();
                    }
                }
            }
        }

        Heading("Questions for the interviewer");
        Text("What would success look like in my first three months?").Wrap();
        Text("What is the most important problem you want this hire to solve?").Wrap();
        using (Row().Gap(10).WrapItems())
        {
            Button("Save practice notes", SaveNotesCommand, ButtonKind.Primary).Disabled(_saving);
            Button("Discard", ReturnCommand).Disabled(_saving);
        }

        Text("Saving keeps one set of questions and typed answers with this application, including in backups. Limit 32 KiB.")
            .Small().Muted().Wrap();
        if (!job.Closed)
        {
            if (job.Next is { } current)
            {
                Text($"{current.Name} · {current.On:d MMM yyyy}. Manage this reminder in Progress.").Small().Muted().Wrap();
            }
            else
            {
                Text("You can add a reminder in Progress after leaving practice.").Small().Muted().Wrap();
            }
        }
    }

    private void Notes()
    {
        if (_saved is not { } sheet)
        {
            return;
        }

        Heading($"{Name(sheet.Copy)} · {sheet.Focus}", $"Saved {sheet.Saved.LocalDateTime:d MMM yyyy}");
        foreach ((int i, var note) in sheet.Notes.Index())
        {
            using (Column(id: i).Gap(6))
            {
                Text(note.Question).Bold().Wrap();
                if (note.Skipped)
                {
                    Text("Skipped").Small().Muted();
                }

                Text(note.Answer.Length == 0 ? "No written answer" : note.Answer).Wrap();
            }
        }

        Button("Remove practice notes", RemoveNotesCommand).AlignSelf(Align.Start).Disabled(_saving);
    }

    private void DecisionPrompt()
    {
        using (Sheet("decision"))
        {
            Heading(_decision switch
            {
                Decision.Replace => "Replace saved notes?",
                Decision.Remove => "Remove saved notes?",
                _ => "Discard this practice session?",
            }, _decision == Decision.Discard ? "Your unsaved answers will be lost."
                : "This removes the previous practice notes from this application.");
            using (Row().WrapItems().Gap(8))
            {
                Button("Cancel", StayCommand);
                Button(_decision == Decision.Replace ? "Replace" : _decision == Decision.Remove ? "Remove" : "Discard",
                    ProceedCommand, ButtonKind.Destructive);
            }
        }
    }

    [Command]
    private void SaveNotes()
    {
        if (_saved is null)
        {
            Persist(SheetToSave());
        }
        else
        {
            _decision = Decision.Replace;
        }
    }

    [Command]
    private void NotesView() => _screen = Screen.Notes;

    [Command]
    private void RemoveNotes() => _decision = Decision.Remove;
}
