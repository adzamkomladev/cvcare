using System.Globalization;
using System.Text.RegularExpressions;
using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Application.Import;

/// <summary>Extract only text present in the source. Preserve ambiguous entries in a section for review.</summary>
public static partial class Prefill
{
    public static CareerProfile Read(string text)
    {
        string[] lines = text.ReplaceLineEndings("\n").Split('\n',
            StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        List<(string Title, List<string> Lines)> groups = [("", [])];
        foreach ((int index, string raw) in lines.Index())
        {
            string line = raw.TrimStart('#', '*', '•', '-', ' ').TrimEnd(':', ' ').Replace("**", "", StringComparison.Ordinal);
            if (line.Length == 0)
            {
                continue;
            }

            if (raw.StartsWith("## ", StringComparison.Ordinal) || Heading().IsMatch(line)
                || (index > 0 && line.Length is > 2 and < 40 && line.Any(char.IsLetter)
                && !line.Any(char.IsLower) && !line.Contains(',') && !line.Contains('@') && line.Contains(' ')))
            {
                groups.Add((line, []));
            }
            else
            {
                groups[^1].Lines.Add(line);
            }
        }

        List<string> header = groups[0].Lines;
        string email = Email().Match(string.Join('\n', header)).Value;
        string phone = Phone().Match(string.Join('\n', header)).Value;
        string website = Website().Match(string.Join('\n', header)).Value;
        string location = header.Where(l => l.Contains('·')).SelectMany(l => l.Split('·', StringSplitOptions.TrimEntries))
            .FirstOrDefault(l => l.Length > 0 && !Email().IsMatch(l) && !Phone().IsMatch(l) && !Website().IsMatch(l)) ?? "";
        string name = header.FirstOrDefault() ?? "";
        string headline = header.Skip(1).FirstOrDefault(l => !Email().IsMatch(l)
            && !Website().IsMatch(l) && !Phone().IsMatch(l)) ?? "";
        List<Role> roles = [];
        List<Skill> skills = [];
        List<Education> education = [];
        List<ProfileSection> sections = [];
        List<string> summary = [];
        foreach ((string title, List<string> body) in groups.Skip(1))
        {
            switch (title.ToLowerInvariant())
            {
                case "profile" or "summary" or "professional summary" or "about me" or "objective":
                    summary.AddRange(body);
                    break;
                case "skills" or "technical skills" or "core competencies":
                    skills.AddRange(body.SelectMany(l => l.Split([',', ';', '·', '|'],
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                        .Select(name => new Skill(FactId.New(), name)));
                    break;
                case "education":
                    foreach (string line in body)
                    {
                        string[] parts = Split(line);
                        education.Add(new Education(FactId.New(), parts[0], parts.ElementAtOrDefault(1) ?? "", null));
                    }

                    break;
                default:
                    List<string> remaining = title.Contains("experience", StringComparison.OrdinalIgnoreCase)
                        || title.Equals("Employment", StringComparison.OrdinalIgnoreCase) ? Work(body, roles) : body;
                    if (remaining.Count > 0)
                    {
                        sections.Add(new ProfileSection(title,
                            [.. remaining.Select(line => new SectionEntry(FactId.New(), line))]));
                    }

                    break;
            }
        }

        if (groups.Count == 1)
        {
            summary.AddRange(header.Skip(1).Where(l => l != headline && !Email().IsMatch(l) && !Phone().IsMatch(l)));
        }

        return new CareerProfile(new ContactDetails(name, email, phone, location, website), headline,
            string.Join('\n', summary), roles, education,
            [.. skills.DistinctBy(skill => skill.Name, StringComparer.OrdinalIgnoreCase)]) { Sections = sections };
    }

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
}
