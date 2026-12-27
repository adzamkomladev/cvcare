using CvCare.Desktop.Look;
using CvCare.Domain.Evidence;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Components;

/// <summary>Where each line of the CV came from, and what was kept out of it.</summary>
internal sealed partial class CvReview
{
    private void Sources(TailoredCv cv)
    {
        using (Row(id: "checked").Gap(10).ItemsStart())
        {
            Icon(Symbols.Shield, role: Role.Decoration).Size(18).TextColor(Colors.Success);
            Text("Each reworded line was checked against the facts under it. The others are your own words.")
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
                    Text(line.Text).Wrap();
                    if (reworded)
                    {
                        foreach (Citation citation in line.Evidence)
                        {
                            Text($"Reworded from: {citation.Text}").Id(citation.Id.Value).Small().Muted().Wrap();
                        }
                    }
                }
            }
        }
    }

    private void KeptOut(TailoredCv cv)
    {
        Text(cv.Rejected.Count == 0
            ? "No lines were kept out."
            : "These lines failed the evidence or writing checks. They are left out of your CV.").Muted().Wrap();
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
