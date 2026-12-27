using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Components;

/// <summary>What the job asks for and how far the profile answers it, then what the checker kept out of the
/// CV.</summary>
public sealed partial class MatchReport : View
{
    public TailoredCv? Cv { get; set; }

    protected override void Render()
    {
        if (Cv is not { } cv)
        {
            return;
        }

        using (Card(Axis.Column).AsPanel())
        {
            int shown = cv.Matches.Count(match => match.Coverage is not Coverage.None);
            Text("What the job asks for").Heading();
            Text($"Your profile shows evidence for {shown} of {cv.Matches.Count}.").Muted().Wrap();
            foreach (RequirementMatch match in cv.Matches)
            {
                Match(match);
            }
        }

        if (cv.Rejected.Count > 0)
        {
            using (Card(Axis.Column).AsPanel())
            {
                Text("Kept out of your CV").Heading();
                Text("The AI wrote these, and your profile doesn't back them up.").Muted().Wrap();
                for (int index = 0; index < cv.Rejected.Count; index++)
                {
                    Rejected(cv.Rejected[index], index);
                }
            }
        }
    }

    private void Match(RequirementMatch match)
    {
        using (Column(id: match.Requirement.Id.Value).Gap(4))
        {
            using (Row().Gap(12).ItemsStart())
            {
                Text(match.Requirement.Text).Wrap().Grow();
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
        }
    }

    private void Rejected(RejectedClaim claim, int id)
    {
        using (Column(id: id).Gap(4))
        {
            Text(claim.Text).Wrap();
            foreach (string reason in claim.Reasons)
            {
                Text(reason).Id(reason).Small().Muted().Wrap();
            }
        }
    }
}
