using CvCare.Domain.Evidence;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Components;

/// <summary>A CV to read through, each line with where it came from.</summary>
public sealed partial class CvPreview : View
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
            Text(cv.Contact.FullName).Title().Wrap();
            if (cv.Headline.Length > 0)
            {
                Text(cv.Headline).Muted().Wrap();
            }

            for (int line = 0; line < cv.Summary.Count; line++)
            {
                Line(cv.Summary[line], id: line);
            }

            foreach (CvRole role in cv.Roles)
            {
                using (Column(id: role.RoleId.Value).Gap(8))
                {
                    Text($"{role.Title}, {role.Employer}").Heading().Wrap();
                    Text($"{role.Period}").Small().Muted();
                    for (int line = 0; line < role.Lines.Count; line++)
                    {
                        Line(role.Lines[line], id: line);
                    }
                }
            }

            Background(cv);
        }
    }

    private void Background(TailoredCv cv)
    {
        if (cv.Education.Count > 0)
        {
            Text("Education").Heading();
            foreach (Education education in cv.Education)
            {
                Text($"{education.Qualification}, {education.Institution}").Id(education.Id.Value).Wrap();
            }
        }

        if (cv.Skills.Count > 0)
        {
            Text("Skills").Heading();
            using (Row().Gap(8).WrapItems())
            {
                foreach (Skill skill in cv.Skills)
                {
                    Badge(skill.Name, NoticeKind.Neutral).Id(skill.Id.Value);
                }
            }
        }
    }

    private void Line(CvLine line, int id)
    {
        using (Column(id: id).Gap(4))
        {
            using (Row().Gap(12).ItemsStart())
            {
                Text(line.Text).Wrap().Grow();
                bool tailored = line.Origin is LineOrigin.Tailored;
                Badge(tailored ? "Reworded" : "Your words", tailored ? NoticeKind.Info : NoticeKind.Neutral);
            }

            if (line.Origin is LineOrigin.Tailored)
            {
                foreach (Citation citation in line.Evidence)
                {
                    Text($"From: {citation.Text}").Id(citation.Id.Value).Small().Muted().Wrap();
                }
            }
        }
    }
}
