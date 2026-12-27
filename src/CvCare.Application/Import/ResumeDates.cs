using System.Globalization;
using System.Text.RegularExpressions;
using CvCare.Domain.Common;

namespace CvCare.Application.Import;

// Recognize a possible boundary even when the dates aren't precise enough to save.
internal sealed partial record ResumeDates(string Before, string After, Period? Period)
{
    private static readonly string[] Formats = ["MMM yyyy", "MMMM yyyy", "yyyy-M", "yyyy/M", "M/yyyy", "M-yyyy"];

    public static ResumeDates? Find(string line)
    {
        Match match = Range().Match(line);
        if (!match.Success)
        {
            return null;
        }

        DateOnly? from = Month(match.Groups[1].Value);
        string until = match.Groups[2].Value;
        DateOnly? to = Month(until);
        bool current = until.Equals("present", StringComparison.OrdinalIgnoreCase)
            || until.Equals("current", StringComparison.OrdinalIgnoreCase);
        Period? period = from is { } start && (current || to >= start) ? new Period(start, to) : null;
        return new ResumeDates(line[..match.Index].TrimEnd(' ', '|', '·', ',', '–', '—'),
            line[(match.Index + match.Length)..].TrimStart(' ', '|', '·', ',', '–', '—'), period);
    }

    private static DateOnly? Month(string text) => DateOnly.TryParseExact(text, Formats,
        CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date) ? date : null;

    private const string Date = @"(?:[a-z]{3,9} \d{4}|\d{4}[-/]\d{1,2}|\d{1,2}[-/]\d{4}|\d{4})";
    [GeneratedRegex(@"\b(" + Date + @")\s*(?:[-–—]|to)\s*(" + Date + @"|present|current)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Range();
}
