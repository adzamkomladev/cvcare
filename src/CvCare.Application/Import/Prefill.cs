using System.Text.RegularExpressions;
using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Application.Import;

/// <summary>Extract only text present in the source. Preserve ambiguous entries in a section for review.</summary>
public static partial class Prefill
{
    internal const StringSplitOptions Tidy = StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries;

    public static CareerProfile Read(string text)
    {
        List<Part> parts = Parts(text);
        ResumeHeader header = new([.. parts[0].Lines.Select(line => line.Text)]);
        List<Role> roles = [];
        List<string> skills = [];
        List<Education> education = [];
        List<ProfileSection> sections = [];
        List<string> summary = [];
        foreach ((string title, List<ResumeLine> lines) in parts.Skip(1))
        {
            switch (title.ToLowerInvariant())
            {
                case "profile" or "summary" or "professional summary" or "about me" or "objective" or "personal statement":
                    summary.Add(string.Join(' ', lines.Select(line => line.Text)));
                    break;
                case "skills" or "technical skills" or "core competencies" or "key skills":
                    skills.AddRange(Skills(lines));
                    break;
                case "education" or "academic background":
                    education.AddRange(new ResumeHistory(lines).Study());
                    break;
                case "experience" or "work experience" or "professional experience" or "employment" or "employment history"
                    or "work history" or "relevant experience":
                    Keep(title, new ResumeHistory(lines).Work(roles));
                    break;
                default:
                    Keep(title, lines.Select(line => line.Text));
                    break;
            }
        }

        if (parts.Count == 1)
        {
            summary.AddRange(header.Other);
        }

        return new CareerProfile(header.Contact, header.Headline, string.Join('\n', summary), roles, education,
            [.. skills.Distinct(StringComparer.OrdinalIgnoreCase).Select(name => new Skill(FactId.New(), name))])
        { Sections = sections };

        void Keep(string title, IEnumerable<string> lines)
        {
            SectionEntry[] entries = [.. lines.Select(line => new SectionEntry(FactId.New(), line))];
            if (entries.Length > 0)
            {
                sections.Add(new ProfileSection(title, entries));
            }
        }
    }

    private static IEnumerable<string> Skills(List<ResumeLine> lines)
    {
        foreach ((int index, ResumeLine line) in lines.Index())
        {
            string text = line.Text;
            int label = text.IndexOf(':');
            if (label is > 0 and < 40)
            {
                text = text[(label + 1)..];
            }
            else if (!line.Bullet && index + 1 < lines.Count && (text.EndsWith(" stacks", StringComparison.OrdinalIgnoreCase)
                || (Category().IsMatch(text) && lines[index + 1].Text.AsSpan().ContainsAny(",;·|"))))
            {
                continue;
            }

            foreach (string item in text.Split([",", ";", "·", "|", "•", "\t", " and "], Tidy))
            {
                string name = item.StartsWith("and ", StringComparison.OrdinalIgnoreCase) ? item[4..].Trim() : item;
                if (name.Length > 0 && !name.TrimEnd('.').Equals("etc", StringComparison.OrdinalIgnoreCase))
                {
                    yield return name;
                }
            }
        }
    }

    private static List<Part> Parts(string text)
    {
        List<Part> parts = [new("", [])];
        foreach (string raw in text.ReplaceLineEndings("\n").Split('\n', Tidy))
        {
            bool bullet = raw[0] is '•' or '▪' or '●' || raw.StartsWith("- ", StringComparison.Ordinal)
                || raw.StartsWith("* ", StringComparison.Ordinal) || raw.StartsWith("– ", StringComparison.Ordinal);
            string line = (bullet ? raw[1..] : raw).TrimStart('#', ' ').Replace("**", "", StringComparison.Ordinal).Trim();
            if (line.Length == 0)
            {
                continue;
            }

            string title = line.TrimEnd(':', ' ');
            if (!bullet && title.Length > 0 && (raw.StartsWith("## ", StringComparison.Ordinal)
                || Heading().IsMatch(title) || (parts.Count > 1 && IsShouted(title))))
            {
                parts.Add(new Part(title, []));
            }
            else
            {
                parts[^1].Lines.Add(new ResumeLine(line, bullet));
            }
        }

        return parts;
    }

    private static bool IsShouted(string line) => line.Length is > 2 and < 40 && line.Contains(' ')
        && line.All(c => char.IsUpper(c) || c == ' ');

    [GeneratedRegex(@"^(?:summary|profile|professional summary|about me|objective|personal statement|(?:work |professional |relevant )?experience|employment|(?:employment|work) history|education|academic background|(?:technical |key )?skills|core competencies|projects|open source|certifications|publications|awards|volunteering|languages|speaking|interests|references)$", RegexOptions.IgnoreCase)]
    private static partial Regex Heading();

    [GeneratedRegex(@"^(?:database systems|databases|infrastructure|(?:programming )?languages|tools|frameworks|technologies|cloud)$", RegexOptions.IgnoreCase)]
    private static partial Regex Category();

    private sealed record Part(string Title, List<ResumeLine> Lines);
}

internal sealed record ResumeLine(string Text, bool Bullet);
