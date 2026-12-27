using System.Globalization;
using System.Text.RegularExpressions;
using CvCare.Domain.Common;

namespace CvCare.Application.Import;

/// <summary>Reads "March 2021 to June 2023" and "since 03/2021". A month is never guessed from a year.</summary>
internal static partial class WrittenDates
{
    private const string Months = "janfebmaraprmayjunjulaugsepoctnovdec";

    /// <summary>The dates between two places in a sentence. Null unless there is one span there, with both ends.</summary>
    /// <param name="next">The sentence after it, which may say that it ended.</param>
    public static Period? Read(string sentence, int start, int end, string next)
    {
        Match[] all = [.. Month().Matches(sentence).Where(month => HasYear(month) || To().IsMatch(sentence[(month.Index + month.Length)..]))];
        return all.Where(month => month.Index < end && month.Index + month.Length > start).ToArray() switch
        {
            [var only] when HasYear(only) && IsOngoing(sentence, only, next) && all[^1] == only => new Period(DateOf(only, only), null),
            [var from, var to] when HasYear(to) && To().Match(sentence, from.Index + from.Length) is { Success: true } between
                && between.Index + between.Length == to.Index && DateOf(from, to) <= DateOf(to, to) => new Period(DateOf(from, to), DateOf(to, to)),
            _ => null,
        };
    }

    private static bool HasYear(Match month) => month.Groups["y"].Success;

    private static bool IsOngoing(string sentence, Match month, string next) =>
        Present().IsMatch(sentence[(month.Index + month.Length)..])
        || (Since().IsMatch(sentence[..month.Index]) && !Ended().IsMatch($"{sentence} {next}"));

    // "March to June 2023" gives the year once, for both.
    private static DateOnly DateOf(Match month, Match other)
    {
        string year = (HasYear(month) ? month : other).Groups["y"].Value.TrimStart('\'');
        int number = month.Groups["m"] is { Success: true, Value: var digits } ? int.Parse(digits, CultureInfo.InvariantCulture)
            : Months.IndexOf(month.Groups["n"].Value[..3], StringComparison.OrdinalIgnoreCase) / 3 + 1;
        return new DateOnly(int.Parse(year, CultureInfo.InvariantCulture) + (year.Length == 2 ? 2000 : 0), number, 1);
    }

    [GeneratedRegex("""
        \b(?<n>jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|june?|july?|aug(?:ust)?|sep(?:t(?:ember)?)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?)\b\.?
          (?:\ \d{1,2}(?:st|nd|rd|th)?\b(?!\d))?(?:,|\ of)?(?:\ (?<y>(?:19|20)\d\d\b|'\d\d\b))?
        |(?<![\w/.]|\d-)(?<m>0?[1-9]|1[0-2])[/.](?<y>(?:19|20)\d\d)(?![\w/]|[.-]\d)
        |(?<![\w/.]|\d-)(?<y>(?:19|20)\d\d)-(?<m>0[1-9]|1[0-2])(?![\w/]|[.-]\d)
        """, RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant)]
    private static partial Regex Month();

    [GeneratedRegex(@"\G\s*(?:-|to|until|till|through)\s*(?=[\p{L}\d])", RegexOptions.IgnoreCase)]
    private static partial Regex To();

    [GeneratedRegex(@"^\s*(?:-|to|until|till)\s*(?:the )?(?:present|now|today|date|this day)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Present();

    [GeneratedRegex(@"\bsince\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Since();

    [GeneratedRegex(@"\b(?:left|until|till|ended|resigned|quit|stopped|retired|finished|redundant|had)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Ended();
}
