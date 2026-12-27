using CvCare.Application.Ai;
using CvCare.Desktop.Look;
using CvCare.Desktop.Tailoring;
using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Components;

/// <summary>How the CV answers the job: a score, and what the job asks for with the gaps first, a line each until it is
/// opened.</summary>
internal sealed partial class CvReview
{
    private const float Indent = 28;

    private void Match(TailoredCv cv)
    {
        foreach (string note in cv.Notes)
        {
            Banner(NoticeKind.Warning, note).Id(note);
        }

        Score(cv);
        Group(cv, Coverage.None, "Not shown yet");
        Group(cv, Coverage.Partial, "Partly shown");
        Group(cv, Coverage.Strong, "Shown");
    }

    private void Score(TailoredCv cv)
    {
        if (_fresh)
        {
            // The ring starts empty and fills, so that the score is seen to be counted.
            At(Now, SettledCommand);
        }

        using (Row(id: "score").Gap(18).ItemsCenter())
        {
            CurrentUi.Score(cv.Score, Rings.Large, empty: _fresh);
            using (Column().Share().Gap(3))
            {
                Text("Match with the job").AsHeading();
                Text($"{cv.ShownInFull} of {cv.Matches.Count} shown, {cv.Shown - cv.ShownInFull} in part").Small().Muted().Wrap();
                if (cv.Estimated)
                {
                    Text("An estimate from matching words. An AI provider reads for meaning.").Small().Muted().Wrap();
                }

                if (_run?.Before is { } before && cv.Score is { } score && before != score)
                {
                    Text($"{(score > before ? "Up" : "Down")} from {before}%").Small().Bold()
                        .TextColor(score > before ? Colors.Success : Colors.Warning);
                }
            }
        }
    }

    private void Group(TailoredCv cv, Coverage coverage, string title)
    {
        int count = cv.Matches.Count(match => match.Coverage == coverage);
        if (count == 0)
        {
            return;
        }

        using (Column(id: title, role: Role.Group, label: title).Gap(2))
        {
            using (Row().Gap(8).ItemsCenter().PadBottom(4))
            {
                Text(title).Small().Bold();
                Text($"{count}").Small().Muted();
            }

            foreach (RequirementMatch match in cv.Matches.Where(match => match.Coverage == coverage))
            {
                Requirement(match);
            }
        }
    }

    private void Requirement(RequirementMatch match)
    {
        string id = match.Requirement.Id.Value;
        bool open = _unfolded.Contains(id);
        EvidenceDraft? draft = _run?.Drafts.GetValueOrDefault(id);
        using (Column(id: id).Margin(new Edges(-10, 0)))
        {
            using (Row(id: "line").ItemsCenter().Radius(Colors.Radius).HoverFill(Colors.Hover))
            {
                using (Row(role: Role.Button, label: match.Requirement.Quote).OnClick(UnfoldCommand(id)).Expanded(open)
                    .Share().Gap(12).ItemsCenter().Pad(10).PadY(9).Radius(Colors.Radius))
                {
                    Mark(match.Coverage, draft?.Saved is not null);
                    Element<Command> quote = Text(match.Requirement.Quote).Share();
                    _ = open ? quote.Wrap().Bold() : quote.Ellipsis();
                    if (match.Requirement.Importance is Importance.NiceToHave)
                    {
                        Text("Nice to have").Caption().Muted();
                    }
                }

                if (match.Coverage is not Coverage.Strong && draft is null && (_run is not null || Revise is not null))
                {
                    Button(Icons.Plus, AddCommand(id), ButtonKind.Ghost, label: $"Add evidence: {match.Requirement.Quote}").Tooltip("Add evidence");
                }
            }

            if (open)
            {
                using (Column(id: "more").Gap(8).PadStart(Indent + 2).PadEnd(10).PadTop(2).PadBottom(12))
                {
                    More(match, draft);
                }
            }
        }
    }

    private void Mark(Coverage coverage, bool added)
    {
        ColorF color = coverage switch
        {
            Coverage.Strong => Colors.Success,
            Coverage.Partial => Colors.Warning,
            _ => Colors.MutedText,
        };
        if (added)
        {
            Icon(Icons.Check, role: Role.Decoration).Size(12).KeepSize().TextColor(Colors.Success);
            return;
        }

        Box(role: Role.Decoration).Size(8).Margin(new Edges(2, 0)).KeepSize().Radius(4)
            .Fill(coverage is Coverage.None ? ColorF.Transparent : color).Border(1.5f, color);
    }

    private void More(RequirementMatch match, EvidenceDraft? draft)
    {
        foreach (Citation citation in match.Evidence)
        {
            Text(citation.Text).Id(citation.Id.Value).Small().Muted().Wrap().LineHeight(1.45f);
        }

        if (match.Evidence.Count == 0 && draft is null)
        {
            Text("Nothing in your profile shows this. Add it if you have done it.").Small().Muted().Wrap();
        }

        if (_run is { } run && run.Ai.Connection.Provider != Provider.Offline && match.Evidence.Count > 0)
        {
            bool first = match.Evidence.All(citation => run.Pins.Contains(citation.Id));
            Button(first ? Icons.Check : Symbols.Up, first ? "Goes first next time" : "Put this first", PinCommand(match, !first),
                ButtonKind.Link, id: "first").AlignSelf(Align.Start);
        }

        if (draft is not null)
        {
            Draft(match.Requirement, draft);
        }
    }

    [Command]
    private void Unfold(string id)
    {
        if (!_unfolded.Add(id))
        {
            _unfolded.Remove(id);
        }
    }

    [Command]
    private void Pin(RequirementMatch match, bool first)
    {
        foreach (Citation citation in match.Evidence)
        {
            _ = first ? _run!.Pins.Add(citation.Id) : _run!.Pins.Remove(citation.Id);
        }
    }
}
