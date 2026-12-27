using System.Text.RegularExpressions;
using CvCare.Application.Export;
using CvCare.Domain.Profiles;

namespace CvCare.Application.Import;

internal sealed partial class ResumeHeader
{
    public ContactDetails Contact { get; }
    public string Headline { get; } = "";
    public List<string> Other { get; } = [];

    public ResumeHeader(List<string> lines)
    {
        string name = lines.FirstOrDefault() ?? "";
        string email = "", location = "";
        List<string> urls = [];
        List<string> numbers = [];
        foreach (string line in lines.Skip(1))
        {
            if (line.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string[] fields = line.Split(['·', '|'], Prefill.Tidy);
            foreach (string field in fields)
            {
                Match address = Email().Match(field);
                Match[] sites = [.. Website().Matches(field).Where(m =>
                    !m.Groups["social"].Success || ContactIcons.ForLink(m.Value) is not null)];
                Match? phone = Phone().Matches(field).FirstOrDefault(number =>
                    !Inside(number, address) && !sites.Any(site => Inside(number, site)));
                if (address.Success && email.Length == 0)
                {
                    email = address.Value;
                }

                urls.AddRange(sites.Select(site => site.Value));

                if (phone is not null)
                {
                    numbers.Add(phone.Value);
                }

                if (address.Success || phone is not null || sites.Length > 0)
                {
                    continue;
                }

                if (location.Length == 0 && (fields.Length > 1 || field.Contains(',')
                    || field.StartsWith("Location:", StringComparison.OrdinalIgnoreCase)))
                {
                    location = field.StartsWith("Location:", StringComparison.OrdinalIgnoreCase) ? field[9..].Trim() : field;
                }
                else if (Headline.Length == 0 && field.Length < 120
                    && (location.Length == 0 || field.Contains(' ') || email.Length == 0))
                {
                    Headline = field;
                }
                else
                {
                    Other.Add(field);
                }
            }
        }

        Contact = new ContactDetails(name, email, string.Join(" | ", numbers.Distinct()), location,
            string.Join(" · ", urls.Distinct(StringComparer.Ordinal)));
    }

    private static bool Inside(Match phone, Match other) =>
        other.Success && phone.Index >= other.Index && phone.Index < other.Index + other.Length;

    [GeneratedRegex(@"(?<![\w.+-])[\w.+-]+@[\w.-]+\.\w+")]
    private static partial Regex Email();

    [GeneratedRegex(@"(?<!\d)\+?\d[\d ()-]{7,24}\d")]
    private static partial Regex Phone();

    [GeneratedRegex(@"(?<![\w.@-])(?:https?://|www\.|(?<social>[\w-]+\.[\w-]+/))\S+", RegexOptions.IgnoreCase)]
    private static partial Regex Website();
}
