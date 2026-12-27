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

        int shown = cv.Matches.Count(match => match.Coverage is not Coverage.None);
        using (Card(Axis.Column).AsPanel())
        {
            using (Column().Gap(10))
            {
                Text("What the job asks for").AsHeading();
                Text($"Your profile shows evidence for {shown} of {cv.Matches.Count}.").Muted().Wrap();
                Progress(cv.Matches.Count == 0 ? 0 : (float)shown / cv.Matches.Count).Height(6).Radius(3).Label("Asked for and shown");
            }

            foreach (RequirementMatch match in cv.Matches)
            {
                Requirement(match);
            }
        }
    }

    private void Requirement(RequirementMatch match)
    {
        using (Column(id: match.Requirement.Id.Value).Gap(4).PadTop(14).Border(new Edges(Top: 1), Colors.Border))
        {
            using (Row().Gap(8).ItemsStart().WrapItems())
            {
                Text(match.Requirement.Quote).Bold().Wrap().Grow().MinWidth(140);
                if (match.Requirement.Importance is Importance.NiceToHave)
                {
                    Badge("Nice to have", NoticeKind.Neutral);
                }

                (string label, NoticeKind kind) = match.Coverage switch
                {
                    Coverage.Strong => ("Shown", NoticeKind.Success),
                    Coverage.Partial => ("Partly", NoticeKind.Warning),
                    _ => ("Not shown", NoticeKind.Error),
                };
                Badge(label, kind);
            }

            foreach (Citation citation in match.Evidence)
            {
                Text(citation.Text).Id(citation.Id.Value).Small().Muted().Wrap();
            }

            if (match.Coverage is Coverage.None)
            {
                Text("Not in your CV. If you do have this, add it to your profile.").Small().Muted().Wrap();
            }
        }
    }

    private void Sources(TailoredCv cv)
    {
        Checked();
        if (cv.Summary.Count > 0)
        {
            using (Card(Axis.Column, id: "summary").AsPanel())
            {
                Text("Profile").AsHeading();
                Lines(cv.Summary);
            }
        }

        foreach (CvRole role in cv.Roles)
        {
            using (Card(Axis.Column, id: role.RoleId.Value).AsPanel())
            {
                Text($"{role.Title}, {role.Employer}").AsHeading();
                Lines(role.Lines);
            }
        }
    }

    private void Checked()
    {
        using (Row(id: "checked").Gap(10).ItemsStart().Pad(14).Radius(Colors.Radius).Fill(Colors.Tint(Colors.Success)))
        {
            Icon(Symbols.Shield, role: Role.Decoration).Size(18).TextColor(Colors.Success);
            Text("Each reworded line was checked against the facts under it. Read them through before you send your CV.")
                .Small().Wrap().Grow();
        }
    }

    private void Lines(IReadOnlyList<CvLine> lines)
    {
        for (int index = 0; index < lines.Count; index++)
        {
            CvLine line = lines[index];
            bool tailored = line.Origin is LineOrigin.Tailored;
            using (Column(id: index).Gap(6))
            {
                using (Row().Gap(12).ItemsStart())
                {
                    Text(line.Text).Wrap().Grow();
                    Badge(tailored ? "Reworded" : "Your words", tailored ? NoticeKind.Info : NoticeKind.Neutral);
                }

                if (tailored)
                {
                    using (Column().Gap(4).PadStart(10).Border(new Edges(Start: 2), Colors.App<Shades>().AccentEdge))
                    {
                        foreach (Citation citation in line.Evidence)
                        {
                            Text(citation.Text).Id(citation.Id.Value).Small().Muted().Wrap();
                        }
                    }
                }
            }
        }
    }

    private void KeptOut(TailoredCv cv)
    {
        if (cv.Rejected.Count == 0)
        {
            Text("Nothing was kept out. All the AI wrote is backed up by your profile.").Muted().Wrap();
            return;
        }

        Text("The AI wrote these, and your profile doesn't back them up. None of them are in your CV.").Muted().Wrap();
        for (int index = 0; index < cv.Rejected.Count; index++)
        {
            using (Card(Axis.Column, id: index).AsPanel().Gap(6))
            {
                Text(cv.Rejected[index].Text).Bold().Wrap();
                foreach (string reason in cv.Rejected[index].Reasons)
                {
                    Text(reason).Id(reason).Small().Muted().Wrap();
                }
            }
        }
    }
}
