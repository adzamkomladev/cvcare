using CvCare.Application.Ai;
using CvCare.Desktop.Tailoring;
using CvCare.Domain.Common;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Components;

/// <summary>Collect several examples, then run the same advert once with all the new evidence.</summary>
public sealed partial class CvReview
{
    internal Revision? Changes { get; set; }
    internal Action? RunAgain { get; set; }
    internal Action<string?>? FromSaved { get; set; }
    private bool _options;

    private void Actions()
    {
        if (Changes is not { } changes)
        {
            if (FromSaved is not null)
            {
                using (Column(id: "revise").Gap(6))
                {
                    Button("Revise CV", AgainCommand).AlignSelf(Align.Start);
                    Text("Open a new draft. This saved application stays as it is.").Small().Muted().Wrap();
                }
            }

            return;
        }

        using (Column(id: "revise").Gap(8))
        {
            using (Row().ItemsCenter().WrapItems().Gap(8))
            {
                if (changes.Drafts.Count == 0)
                {
                    Button("Tailor again", AgainCommand).Disabled(changes.Busy);
                }

                if (changes.Provider != Provider.Offline)
                {
                    Button(_options ? "Hide options" : "Writing options", OptionsCommand, ButtonKind.Link);
                }
            }

            if (_options && changes.Provider != Provider.Offline)
            {
                Place(changes.Writing);
            }

            Text(changes.Provider == Provider.Offline
                ? "Offline ranks your own words. Add examples below to improve the match."
                : Format($"Tailor again with {changes.Provider}. Add examples or highlight facts to put first."))
                .Small().Muted().Wrap();
        }
    }

    private void Improve(RequirementMatch match)
    {
        string id = match.Requirement.Id.Value;
        if (Changes is { } changes)
        {
            if (changes.Provider != Provider.Offline && match.Evidence.Count > 0)
            {
                Checkbox("Highlight these facts", Highlighted(match), HighlightCommand(match), id: "highlight");
            }

            if (changes.Drafts.TryGetValue(id, out EvidenceDraft? draft))
            {
                Editor(id, draft, changes);
                return;
            }
        }

        if (match.Coverage != Coverage.Strong && (FromSaved is not null || Changes is not null))
        {
            Button("Add evidence", AddCommand(id), ButtonKind.Link).AlignSelf(Align.Start);
        }
    }

    private void Editor(string id, EvidenceDraft draft, Revision changes)
    {
        using (Column(id: "example").Gap(10).Pad(14).Radius(Colors.Radius).Fill(Colors.Well))
        {
            using (Field("Where did you do this?").FillWidth())
            {
                Select(draft.Place, draft.Places).FillWidth();
            }

            using (Field("Your evidence", null, "One example per line. Say how much you did.").FillWidth())
            {
                TextField(draft.Text, "What did you do, and what changed?").Height(88).FillWidth();
            }

            Text(changes.Drafts.Count > 1 && !changes.Ready
                ? "Choose a destination and fill in each example, or discard the empty ones."
                : "Saves your words to your profile, then checks the same advert again.").Small().Muted().Wrap();
            using (Row().Gap(8).ItemsCenter().WrapItems())
            {
                Button(changes.Drafts.Count > 1 ? "Save all & tailor again" : "Save & tailor again",
                    AgainCommand, ButtonKind.Primary).Disabled(!changes.Ready || changes.Busy);
                Button("Discard", DiscardCommand(id), ButtonKind.Link);
            }
        }
    }

    private bool Highlighted(RequirementMatch match)
    {
        foreach (var citation in match.Evidence)
        {
            if (!Changes!.Highlights.Contains(citation.Id))
            {
                return false;
            }
        }

        return true;
    }

    [Command]
    private void Highlight(RequirementMatch match)
    {
        bool remove = Highlighted(match);
        foreach (var citation in match.Evidence)
        {
            HashSet<FactId> highlights = Changes!.Highlights;
            if (remove)
            {
                highlights.Remove(citation.Id);
            }
            else
            {
                highlights.Add(citation.Id);
            }
        }
    }

    [Command]
    private void Options() => _options = !_options;

    [Command]
    private void Discard(string id) => Changes?.Drafts.Remove(id);

    [Command]
    private void Add(string id)
    {
        Changes?.Add(id);
        FromSaved?.Invoke(id);
        ScrollIntoView(id);
    }

    [Command]
    private void Again()
    {
        RunAgain?.Invoke();
        FromSaved?.Invoke(null);
    }
}
