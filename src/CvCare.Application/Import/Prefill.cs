using System.Globalization;
using System.Text.RegularExpressions;
using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Application.Import;

/// <summary>Extract only text present in the source. Preserve ambiguous entries in a section for review.</summary>
public static partial class Prefill
{
    private const StringSplitOptions Tidy = StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries;

    public static CareerProfile Read(string text)
    {
        List<Part> parts = Parts(text);
        List<string> header = parts[0].Lines;
        ContactDetails contact = Contact(header);
        string headline = header.Skip(1).FirstOrDefault(line => !IsContact(line)) ?? "";
        List<Role> roles = [];
        List<Skill> skills = [];
        List<Education> education = [];
        List<ProfileSection> sections = [];
        List<string> summary = [];
        foreach ((string title, List<string> lines) in parts.Skip(1))
        {
            switch (title.ToLowerInvariant())
            {
                case "profile" or "summary" or "professional summary" or "about me" or "objective":
                    summary.AddRange(lines);
                    break;
                case "skills" or "technical skills" or "core competencies":
                    skills.AddRange(lines.SelectMany(line => line.Split([',', ';', '·', '|'], Tidy))
                        .Select(name => new Skill(FactId.New(), name)));
                    break;
                case "education":
                    education.AddRange(lines.Select(Split)
                        .Select(names => new Education(FactId.New(), names[0], names.ElementAtOrDefault(1) ?? "", null)));
                    break;
                case var work when work == "employment" || work.Contains("experience", StringComparison.Ordinal):
                    Keep(title, Work(lines, roles));
                    break;
                default:
                    Keep(title, lines);
                    break;
            }
        }

        // With no headings at all, what follows the name is the best summary there is.
        if (parts.Count == 1)
        {
            summary.AddRange(header.Skip(1).Where(line => line != headline && !Email().IsMatch(line) && !Phone().IsMatch(line)));
        }

        return new CareerProfile(contact, headline, string.Join('\n', summary), roles, education,
            [.. skills.DistinctBy(skill => skill.Name, StringComparer.OrdinalIgnoreCase)])
        { Sections = sections };

        void Keep(string title, List<string> lines)
        {
            if (lines.Count > 0)
            {
                sections.Add(new ProfileSection(title, [.. lines.Select(line => new SectionEntry(FactId.New(), line))]));
            }
        }
    }

    // The lines under each heading. The first part has no title: it is what stands above them all.
    private static List<Part> Parts(string text)
    {
        List<Part> parts = [new("", [])];
        foreach ((int index, string raw) in text.ReplaceLineEndings("\n").Split('\n', Tidy).Index())
        {
            string line = raw.TrimStart('#', '*', '•', '-', ' ').TrimEnd(':', ' ').Replace("**", "", StringComparison.Ordinal);
            if (line.Length > 0 && (raw.StartsWith("## ", StringComparison.Ordinal) || Heading().IsMatch(line) || (index > 0 && IsShouted(line))))
            {
                parts.Add(new Part(line, []));
            }
            else if (line.Length > 0)
            {
                parts[^1].Lines.Add(line);
            }
        }

        return parts;
    }

    // A few words all in capitals.
    private static bool IsShouted(string line) => line.Length is > 2 and < 40 && line.Contains(' ')
        && line.Any(char.IsLetter) && !line.Any(char.IsLower) && !line.Contains(',') && !line.Contains('@');

    private static ContactDetails Contact(List<string> header)
    {
        string all = string.Join('\n', header);
        string location = header.Where(line => line.Contains('·')).SelectMany(line => line.Split('·', Tidy))
            .FirstOrDefault(part => !IsContact(part)) ?? "";
        return new ContactDetails(
            header.FirstOrDefault() ?? "", Email().Match(all).Value, Phone().Match(all).Value, location, Website().Match(all).Value);
    }

    private static bool IsContact(string text) => Email().IsMatch(text) || Phone().IsMatch(text) || Website().IsMatch(text);

    private static List<string> Work(List<string> lines, List<Role> roles)
    {
        List<string> unparsed = [];
        List<Achievement>? achievements = null;
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i];
            Match match = Dates().Match(line);
            bool next = !match.Success && i + 1 < lines.Count && (match = Dates().Match(lines[i + 1])).Success;
            string[] parts = Split(next || !match.Success ? line : line[..match.Index].TrimEnd(' ', '|', '·'));
            if (match.Success && parts.Length == 2 && Month(match.Groups[1].Value) is { } start)
            {
                DateOnly? end = Month(match.Groups[2].Value);
                if ((end is null && !match.Groups[2].Value.Equals("present", StringComparison.OrdinalIgnoreCase))
                    || end < start)
                {
                    unparsed.Add(line);
                    continue;
                }

                achievements = [];
                string dates = next ? lines[i + 1] : line;
                string location = dates[(match.Index + match.Length)..].TrimStart(' ', '|', '·', ',');
                roles.Add(new Role(FactId.New(), parts[0], parts[1], location, new Period(start, end), achievements));
                if (next)
                {
                    i++;
                }
            }
            else if (achievements is not null && !match.Success)
            {
                achievements.Add(new Achievement(FactId.New(), line));
            }
            else
            {
                unparsed.Add(line);
            }
        }

        return unparsed;
    }

    private static DateOnly? Month(string text) => DateOnly.TryParseExact(text, ["MMM yyyy", "MMMM yyyy", "yyyy-MM"],
        CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date) ? date : null;

    private static string[] Split(string line) =>
        line.Split([" at ", " | ", ", ", " · ", " — "], 2, StringSplitOptions.TrimEntries);

    [GeneratedRegex(@"^(?:summary|profile|professional summary|about me|objective|(?:work |professional )?experience|employment|education|(?:technical )?skills|core competencies|projects|open source|certifications|publications|awards|volunteering|languages|speaking|interests|references)$", RegexOptions.IgnoreCase)]
    private static partial Regex Heading();

    [GeneratedRegex(@"[\w.+-]+@[\w.-]+\.\w+", RegexOptions.NonBacktracking)]
    private static partial Regex Email();

    [GeneratedRegex(@"\+?\d[\d ()-]{7,}\d")]
    private static partial Regex Phone();

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex Website();

    [GeneratedRegex(@"([A-Za-z]{3,9} \d{4}|\d{4}-\d{2})\s*[-–—]\s*([A-Za-z]{3,9} \d{4}|\d{4}-\d{2}|present)", RegexOptions.IgnoreCase)]
    private static partial Regex Dates();

    private sealed record Part(string Title, List<string> Lines);
}
