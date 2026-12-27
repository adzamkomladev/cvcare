using CvCare.Desktop.Look;
using CvCare.Desktop.Tailoring;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Components;

/// <summary>Adding evidence, each piece saved by itself, and the one button that then tailors the CV again with all of
/// it.</summary>
internal sealed partial class CvReview
{
    private const float OptionsWidth = 340;

    private void Draft(Requirement requirement, EvidenceDraft draft)
    {
        using (Column(id: "draft").Gap(10).Pad(12).Radius(Colors.Radius).Fill(Colors.Well))
        {
            if (draft.Editing)
            {
                Editor(requirement.Id.Value, draft);
            }
            else
            {
                Text(draft.Text.Value).Wrap();
                using (Row().Gap(12).ItemsCenter())
                {
                    Text("Saved to your profile").Small().TextColor(Colors.Success).Grow();
                    Button("Edit", RewriteCommand(draft), ButtonKind.Link, label: $"Edit evidence: {requirement.Quote}")
                        .Disabled(draft.Storing);
                    Button("Remove", TakeBackCommand(requirement.Id.Value), ButtonKind.Link,
                        label: $"Remove evidence: {requirement.Quote}").Disabled(draft.Storing);
                }
            }

            if (draft.Problem is { } problem)
            {
                Text(problem).Small().TextColor(Colors.Error).Wrap();
            }
        }
    }

    private void Editor(string id, EvidenceDraft draft)
    {
        Text("Where did you do this?").Small().Bold();
        Select(draft.Place, draft.Places, label: "Where did you do this?").FillWidth();
        TextField(draft.Text, "What did you do, and what changed?", id: WordsOf(id), label: "Your evidence").Height(84).FillWidth();
        using (Row().Gap(8).ItemsCenter())
        {
            Button("Save", SaveCommand(draft)).Bold().Disabled(!draft.Ready);
            Button("Cancel", DiscardCommand(id), ButtonKind.Ghost).Disabled(draft.Storing);
        }
    }

    // It stays in place under what scrolls, so that it is at hand once the last piece is saved.
    private void Next(float side)
    {
        if (_run is null && Revise is null)
        {
            return;
        }

        Box(role: Role.Decoration).Height(1).FillWidth().KeepSize().Fill(Colors.Border);
        using (Row(id: "next").Gap(8).ItemsCenter().KeepSize().PadX(side).PadY(12))
        {
            if (_run is not { } run)
            {
                Text("Your saved CV stays as it is.").Small().Muted().Share().Ellipsis();
                Button("Revise CV", ReviseSavedCommand);
                return;
            }

            Text(run switch
            {
                { Typing: true } => "Save what you typed first",
                { Additions: 0 } => "Add evidence, then tailor once",
                _ => Format($"{run.Additions} {(run.Additions == 1 ? "addition" : "additions")} ready"),
            }).Small().Bold(run.Additions > 0).Muted(run.Additions == 0).Share().Ellipsis();
            using (Row(id: "options"))
            {
                Button(Symbols.Sliders, OptionsCommand, ButtonKind.Ghost, label: "Tailoring options").Tooltip("Tailoring options");
                if (_options)
                {
                    using (Popup(PopupPlacement.AboveEnd, label: "Tailoring options").OnDismiss(OptionsCommand)
                        .Width(OptionsWidth).Pad(18).Gap(16))
                    {
                        Place(run.Ai);
                    }
                }
            }

            Button("Re-tailor CV", AgainCommand, run.Additions > 0 ? ButtonKind.Primary : ButtonKind.Standard).Bold()
                .Disabled(run.Typing || run.Storing || run.Saving || !run.Ai.Connection.Valid);
        }
    }

    private static string WordsOf(string id) => $"words-{id}";

    [Command]
    private void Add(string id)
    {
        if (_run is not { } run)
        {
            Revise?.Invoke(id);
            return;
        }

        _revising!.Add(run, id);
        _unfolded.Add(id);
        ScrollIntoView(id);
        Focus(WordsOf(id));
    }

    [Command]
    private void Rewrite(EvidenceDraft draft) => draft.Edit();

    [Command]
    private void Save(EvidenceDraft draft) => _revising?.Save(draft);

    [Command]
    private void Discard(string id)
    {
        // Words that were saved before go back to how they were saved.
        if (_run?.Drafts.GetValueOrDefault(id) is { } draft && !draft.Restore())
        {
            _revising!.Discard(_run, id);
        }
    }

    [Command]
    private void TakeBack(string id) => _revising!.TakeBack(_run!, id);

    [Command]
    private void Options() => _options = !_options;

    [Command]
    private void ReviseSaved() => Revise?.Invoke(null);

    [Command]
    private void Again()
    {
        _options = false;
        _revising!.Again(_run!);
    }
}
