using System.Text;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Export;

/// <summary>A CV as Markdown: plain enough to paste anywhere, and to check the content before any layout.</summary>
public static class MarkdownCv
{
    public static string Render(TailoredCv cv)
    {
        StringBuilder text = new();
        Line(text, $"# {cv.Contact.FullName}");
        if (cv.Headline.Length > 0)
        {
            Line(text, $"**{cv.Headline}**");
        }

        Line(text, Joined(" · ", cv.Contact.Email, cv.Contact.Phone, cv.Contact.Location, cv.Contact.Website));
        Section(text, "Summary", [string.Join(' ', cv.Summary.Select(line => AsSentence(line.Text)))]);
        Section(text, "Experience", cv.Roles.Select(Describe));
        Section(text, "Education", cv.Education.Select(Describe));
        Section(text, "Skills", [string.Join(", ", cv.Skills.Select(skill => skill.Name))]);
        foreach (ProfileSection section in cv.Sections)
        {
            Section(text, section.Title, section.Entries.Select(entry => $"- {entry.Text}"));
        }

        return text.ToString().TrimEnd() + "\n";
    }

    private static string Describe(CvRole role)
    {
        string bullets = string.Concat(role.Lines.Select(line => $"\n- {line.Text}"));
        string heading = $"### {Joined(", ", role.Title, role.Employer)}\n{Joined(" · ", $"{role.Period}", role.Location)}";
        return bullets.Length > 0 ? $"{heading}\n{bullets}" : heading;
    }

    private static string Describe(Education education) => Joined(
        " · ", $"**{education.Qualification}**", education.Institution, education.Period is { } period ? $"{period}" : "");

    private static void Section(StringBuilder text, string title, IEnumerable<string> parts)
    {
        string body = string.Join("\n\n", parts.Where(part => part.Length > 0));
        if (body.Length > 0)
        {
            Line(text, $"## {title}");
            Line(text, body);
        }
    }

    private static void Line(StringBuilder text, string line)
    {
        if (line.Length > 0)
        {
            text.Append(line).Append("\n\n");
        }
    }

    private static string Joined(string separator, params IEnumerable<string> parts) =>
        string.Join(separator, parts.Where(part => part.Length > 0));

    private static string AsSentence(string text) => text[^1] is '.' or '!' or '?' ? text : text + ".";
}
