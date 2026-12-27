using CvCare.Desktop.Look;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;
using Role = CushtyUI.Role;

namespace CvCare.Desktop.Components;

/// <summary>A CV as a sheet of paper. It is black on white in every theme, since that is how it is read.</summary>
public sealed partial class CvPaper : View
{
    /// <summary>What turns into this paper has it as its morph key.</summary>
    public const string Sheet = "paper";

    private const float SheetWidth = 720;
    private const float BodySize = 13;
    private static readonly ColorF Ink = ColorF.FromRgb(0x111827);
    private static readonly ColorF Faded = ColorF.FromRgb(0x4B5563);
    private static readonly ColorF Rule = ColorF.FromRgb(0xD1D5DB);

    public TailoredCv? Cv { get; set; }

    protected override void Render()
    {
        if (Cv is not { } cv)
        {
            return;
        }

        float margin = Below(700) ? 24 : 48;
        using (Column(role: Role.Article, label: "Your CV").FillWidth().MaxWidth(SheetWidth).MinHeight(900).AlignSelf(Align.Center)
            .Pad(margin).Gap(18).Fill(ColorF.White).Radius(3)
            .Shadow(Colors.App<Shades>().PaperShadow).Morph(Sheet).Animate(Moves.Arrive))
        {
            Heading(cv);
            if (cv.Summary.Count > 0)
            {
                using (Part("Profile"))
                {
                    for (int line = 0; line < cv.Summary.Count; line++)
                    {
                        Body(cv.Summary[line].Text).Id(line);
                    }
                }
            }

            if (cv.Roles.Count > 0)
            {
                using (Part("Experience"))
                {
                    foreach (CvRole role in cv.Roles)
                    {
                        Experience(role);
                    }
                }
            }

            Background(cv);
            foreach ((int index, ProfileSection section) in cv.Sections.Index())
            {
                using (Part(section.Title).Id(index))
                {
                    foreach (SectionEntry entry in section.Entries)
                    {
                        Body(entry.Text).Id(entry.Id.Value);
                    }
                }
            }
        }
    }

    private void Heading(TailoredCv cv)
    {
        using (Column(id: "heading").Gap(4).PadBottom(14).BorderBottom(1.5f, Ink))
        {
            Text(cv.Contact.FullName).FontSize(25).Bold().TextColor(Ink).Wrap();
            if (cv.Headline.Length > 0)
            {
                Text(cv.Headline).FontSize(14).TextColor(Faded).Wrap();
            }

            using (Row().Gap(14).WrapItems().PadTop(4))
            {
                ContactDetails contact = cv.Contact;
                Reach(contact.Location, "location");
                Reach(contact.Email, "email");
                Reach(contact.Phone, "phone");
                Reach(contact.Website, "website");
            }
        }
    }

    private void Reach(string detail, string id)
    {
        if (detail.Length > 0)
        {
            Text(detail).Id(id).FontSize(12).TextColor(Faded);
        }
    }

    private void Experience(CvRole role)
    {
        using (Column(id: role.RoleId.Value).Gap(5).PadBottom(6))
        {
            using (Row().Gap(12).ItemsBaseline())
            {
                Text(role.Title).FontSize(14).Bold().TextColor(Ink).Wrap().Grow();
                Text($"{role.Period}").FontSize(12).TextColor(Faded).KeepSize();
            }

            Text(role.Location.Length > 0 ? Format($"{role.Employer} · {role.Location}") : role.Employer)
                .FontSize(BodySize).TextColor(Faded).Wrap();
            for (int line = 0; line < role.Lines.Count; line++)
            {
                using (Row(id: line).Gap(9).ItemsStart().PadStart(4))
                {
                    Text("•", role: Role.Decoration).FontSize(BodySize).LineHeight(1.5f).TextColor(Faded);
                    Body(role.Lines[line].Text).Grow();
                }
            }
        }
    }

    private void Background(TailoredCv cv)
    {
        if (cv.Education.Count > 0)
        {
            using (Part("Education"))
            {
                foreach (Education education in cv.Education)
                {
                    using (Column(id: education.Id.Value).Gap(2))
                    {
                        using (Row().Gap(12).ItemsBaseline())
                        {
                            Text(education.Qualification).FontSize(14).Bold().TextColor(Ink).Wrap().Grow();
                            if (education.Period is { } period)
                            {
                                Text($"{period}").FontSize(12).TextColor(Faded).KeepSize();
                            }
                        }

                        Text(education.Institution).FontSize(BodySize).TextColor(Faded).Wrap();
                    }
                }
            }
        }

        if (cv.Skills.Count > 0)
        {
            using (Part("Skills"))
            {
                using (Row().Gap(4).WrapItems())
                {
                    for (int index = 0; index < cv.Skills.Count; index++)
                    {
                        Skill skill = cv.Skills[index];
                        bool last = index == cv.Skills.Count - 1;
                        Body(last ? skill.Name : Format($"{skill.Name},")).Id(skill.Id.Value);
                    }
                }
            }
        }
    }

    private Container<Command> Part(string title)
    {
        Container<Command> part = Column(id: title).Gap(9);
        using (Column().PadBottom(5).BorderBottom(1, Rule))
        {
            Text(title.ToUpperInvariant()).FontSize(11).Bold().LetterSpacing(0.9f).TextColor(Faded).HeadingLevel(3);
        }

        return part;
    }

    private Element<Command> Body(ReadOnlySpan<char> text) =>
        Text(text).FontSize(BodySize).LineHeight(1.5f).TextColor(Ink).Wrap();
}
