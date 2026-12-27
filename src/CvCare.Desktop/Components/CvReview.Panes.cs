using CvCare.Desktop.Look;
using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Components;

/// <summary>What each pane beside the paper says.</summary>
public sealed partial class CvReview
{
    private void Open(TailoredCv cv)
    {
        switch (_pane)
        {
            case Pane.Match:
                Match(cv);
                break;
            case Pane.Sources:
                Sources(cv);
                break;
            default:
                KeptOut(cv);
                break;
        }
    }

    private void Match(TailoredCv cv)
    {
        foreach (string note in cv.Notes)
        {
            Banner(NoticeKind.Warning, note).Id(note);
        }

        Score(cv);
        foreach (RequirementMatch match in cv.Matches)
        {
            Requirement(match);
        }
    }

    private void Score(TailoredCv cv)
    {
        int all = cv.Matches.Count;
        int strong = cv.ShownInFull;
        int shown = cv.Shown;
        float whole = _fresh || all == 0 ? float.PositiveInfinity : all;
        if (_fresh)
        {
            // The ring starts empty and fills, so that the score is seen to be counted.
            At(Now, SettledCommand);
        }

        using (Row(id: "score").Gap(24).ItemsCenter())
        {
            using (CurrentUi.Ring(116, Format($"{shown} of {all} asked for are shown"),
                new Arc(Colors.Warning, shown / whole), new Arc(Colors.Success, strong / whole)))
            {
                Text($"{shown}").Role(Role.Decoration).AsTitle();
                Text($"of {all}").Role(Role.Decoration).Small().Muted();
            }

            using (Column().Share().Gap(6))
            {
                Text("What you can show").AsHeading();
                Tally(Colors.Success, strong, "shown");
                Tally(Colors.Warning, shown - strong, "partly shown");
                Tally(Colors.Track, all - shown, "not in your profile");
            }
        }
    }

    private void Tally(ColorF color, int count, string what)
    {
        using (Row(id: what).Gap(10).ItemsCenter())
        {
            Box(role: Role.Decoration).Size(8).KeepSize().Radius(4).Fill(color);
            Text($"{count} {what}").Small().Muted().Wrap();
        }
    }

    private void Requirement(RequirementMatch match)
    {
        (string label, NoticeKind kind) = match.Coverage switch
        {
            Coverage.Strong => ("Shown", NoticeKind.Success),
            Coverage.Partial => ("Partly", NoticeKind.Warning),
            _ => ("Not shown", NoticeKind.Neutral),
        };
        using (Column(id: match.Requirement.Id.Value).Gap(4))
        {
            using (Row().Gap(12).ItemsStart())
            {
                Text(match.Requirement.Quote).Bold().Wrap().Grow();
                Badge(label, kind);
            }

            foreach (Citation citation in match.Evidence)
            {
                Text(citation.Text).Id(citation.Id.Value).Small().Muted().Wrap();
            }

            if (match.Coverage is Coverage.None)
            {
                Text(match.Requirement.Importance is Importance.NiceToHave
                    ? "Nice to have. If you do have it, add it to your profile."
                    : "If you do have this, add it to your profile.").Small().Muted().Wrap();
            }
        }
    }

    private void Sources(TailoredCv cv)
    {
        using (Row(id: "checked").Gap(10).ItemsStart())
        {
            Icon(Symbols.Shield, role: Role.Decoration).Size(18).TextColor(Colors.Success);
            Text("Each reworded line was checked against the facts under it. Read them through before you send your CV.")
                .Muted().Wrap().Grow();
        }

        if (cv.Summary.Count > 0)
        {
            Lines("summary", "Profile", cv.Summary);
        }

        foreach (CvRole role in cv.Roles)
        {
            Lines(role.RoleId.Value, Format($"{role.Title}, {role.Employer}"), role.Lines);
        }
    }

    private void Lines(string id, ReadOnlySpan<char> title, IReadOnlyList<CvLine> lines)
    {
        using (Column(id: id).Gap(14))
        {
            Text(title).AsHeading();
            foreach ((int index, CvLine line) in lines.Index())
            {
                bool reworded = line.Origin is LineOrigin.Tailored;
                using (Column(id: index).Gap(4))
                {
                    using (Row().Gap(12).ItemsStart())
                    {
                        Text(line.Text).Wrap().Grow();
                        Badge(reworded ? "Reworded" : "Your words", reworded ? NoticeKind.Info : NoticeKind.Neutral);
                    }

                    if (reworded)
                    {
                        foreach (Citation citation in line.Evidence)
                        {
                            Text($"From: {citation.Text}").Id(citation.Id.Value).Small().Muted().Wrap();
                        }
                    }
                }
            }
        }
    }

    private void KeptOut(TailoredCv cv)
    {
        Text(cv.Rejected.Count == 0
            ? "Nothing was kept out. All the AI wrote is backed up by your profile."
            : "The AI wrote these, and your profile doesn't back them up. None of them are in your CV.").Muted().Wrap();
        foreach ((int index, RejectedClaim line) in cv.Rejected.Index())
        {
            using (Column(id: index).Gap(6))
            {
                Text(line.Text).Bold().Wrap();
                foreach (string reason in line.Reasons)
                {
                    Text(reason).Id(reason).Small().Muted().Wrap();
                }
            }
        }
    }
}
