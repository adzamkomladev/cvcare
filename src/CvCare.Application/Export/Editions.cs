using System.Text;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Export;

public static class Editions
{
    public static CvDocument Create(TailoredCv cv, Template template)
    {
        CvDocument document = Create(cv, template.Style);
        List<string> order = [.. template.Order];
        return document with
        {
            Sections = [.. document.Sections.OrderBy(section => (uint)order.IndexOf(section.Title))
                .Select(section => section with { Sidebar = template.Sidebar.Contains(section.Title) })],
        };
    }

    public static CvDocument Create(TailoredCv cv, PaperStyle style)
    {
        ContactDetails contact = cv.Contact;
        Paragraph[] header =
        [
            new(Ink.Name, contact.FullName),
            new(Ink.Headline, cv.Headline),
            new(Ink.Contact, Join(contact.Email, contact.Phone, contact.Location, contact.Website)),
        ];
        List<PaperSection> sections =
        [
            new("Summary", false, [.. cv.Summary.Select(line => Item(Ink.Body, line.Text, line))]),
            new("Experience", false, [.. cv.Roles.Select(RoleItem)]),
            new("Education", true, [.. cv.Education.Select(education => new PaperItem(
                [new(Ink.Title, education.Qualification),
                 new(Ink.Detail, Join(education.Institution, education.Period?.ToString() ?? ""))]))]),
            new("Skills", true, [.. cv.Skills.Select(skill => Item(Ink.Skill, skill.Name))]),
            .. cv.Sections.Select(section => new PaperSection(section.Title, false,
                [.. section.Entries.Select(entry => Item(Ink.Bullet, entry.Text))])),
        ];
        return new CvDocument(header, [.. sections.Where(section => section.Items.Count > 0)], style);
    }

    public static IEnumerable<Paragraph> Body(CvDocument document, bool sidebar)
    {
        foreach (PaperSection section in document.Sections)
        {
            if (!section.Visible || sidebar != (section.Sidebar && document.Style.Columns != Columns.Full))
            {
                continue;
            }

            Paragraph[] lines = [.. section.Items.Where(item => item.Visible)
                .SelectMany(item => item.Lines).Where(line => line.Printed)];
            if (lines.Length == 0)
            {
                continue;
            }

            yield return new Paragraph(Ink.Heading, section.Title);
            if (lines[0].Kind == Ink.Skill && document.Style.Skills != SkillLayout.List)
            {
                string separator = document.Style.Skills == SkillLayout.Inline ? ", " : "  ·  ";
                yield return new Paragraph(Ink.Body, string.Join(separator, lines.Select(line => line.Text)));
                continue;
            }

            foreach (Paragraph line in lines)
            {
                yield return line;
            }
        }
    }

    /// <summary>A CV that hasn't been edited, as Markdown.</summary>
    public static string Markdown(TailoredCv cv) => Markdown(Create(cv, PaperStyle.Classic));

    /// <summary>Plain enough to paste anywhere.</summary>
    public static string Markdown(CvDocument document)
    {
        StringBuilder text = new();
        bool inList = false;
        foreach (Paragraph p in document.Header.Where(line => line.Printed)
            .Concat(Body(document, false)).Concat(Body(document, true)))
        {
            bool item = p.Kind is Ink.Bullet or Ink.Skill;
            string prefix = p.Kind switch
            {
                Ink.Name => "# ",
                Ink.Heading => "## ",
                Ink.Title => "### ",
                Ink.Bullet or Ink.Skill => "- ",
                _ => "",
            };
            text.Append(inList && !item ? "\n" : "").Append(prefix).Append(p.Text).Append(item ? "\n" : "\n\n");
            inList = item;
        }

        return text.ToString().TrimEnd() + "\n";
    }

    private static string Join(params string[] parts) =>
        string.Join("  ·  ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));

    private static PaperItem Item(Ink ink, string value, CvLine? source = null) => new([new(ink, value, Source: source)]);

    private static PaperItem RoleItem(CvRole role) => new(
    [
        new(Ink.Title, $"{role.Title}, {role.Employer}"),
        new(Ink.Detail, Join(role.Period.ToString(), role.Location)),
        .. role.Lines.Select(line => new Paragraph(Ink.Bullet, line.Text, Source: line)),
    ]);
}

public sealed record PaperPreview(int Pages, byte[] Png);

public interface IPaper
{
    PaperPreview Preview(CvDocument document, int page);

    Task ExportAsync(CvDocument document, string path, CancellationToken cancellation);
}
