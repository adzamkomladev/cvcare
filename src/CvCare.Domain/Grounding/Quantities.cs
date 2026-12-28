using System.Globalization;
using System.Text.RegularExpressions;

namespace CvCare.Domain.Grounding;

/// <summary>Finds the numbers in a text and puts each in one form, so "2 million", "2m" and "2,000,000" are the same
/// number, and "40%", "40" and "$40" are three.</summary>
internal static partial class Quantities
{
    // decimal holds 28 digits; anything longer than this isn't a quantity on a CV.
    private const int MaxDigits = 15;

    private static readonly Dictionary<string, string> NumberWords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["two"] = "2",
        ["three"] = "3",
        ["four"] = "4",
        ["five"] = "5",
        ["six"] = "6",
        ["seven"] = "7",
        ["eight"] = "8",
        ["nine"] = "9",
        ["ten"] = "10",
        ["eleven"] = "11",
        ["twelve"] = "12",
        ["thirteen"] = "13",
        ["fourteen"] = "14",
        ["fifteen"] = "15",
        ["sixteen"] = "16",
        ["seventeen"] = "17",
        ["eighteen"] = "18",
        ["nineteen"] = "19",
        ["twenty"] = "20",
        ["thirty"] = "30",
        ["forty"] = "40",
        ["fifty"] = "50",
        ["sixty"] = "60",
        ["seventy"] = "70",
        ["eighty"] = "80",
        ["ninety"] = "90",
        ["hundred"] = "100",
        ["dozen"] = "12",
        ["halved"] = "50%",
        ["doubled"] = "2",
        ["tripled"] = "3",
        ["quadrupled"] = "4",
    };

    /// <summary>Each number, as written and as compared.</summary>
    public static IEnumerable<(string Written, string Value, int Index)> In(string text)
    {
        foreach (Match scale in BareScalePattern().Matches(text))
        {
            yield return (scale.Value, scale.Value.ToLowerInvariant(), scale.Index);
        }

        foreach (Match match in NumberPattern().Matches(text))
        {
            string value = ValueOf(match.Groups["digits"].Value, match.Groups["unit"].Value);
            yield return (match.Value.Trim(), match.Groups["currency"].Value + value, match.Index);
        }

        foreach (Match match in LetterWordPattern().Matches(text))
        {
            if (NumberWords.TryGetValue(match.Value, out string? value))
            {
                yield return (match.Value, value, match.Index);
            }
        }
    }

    public static bool IsQuantity(string word) => NumberPattern().Match(word) is { Success: true } match
        && match.Length == word.Length;

    private static string ValueOf(string digits, string unit)
    {
        string plain = digits.Replace(",", "", StringComparison.Ordinal);
        if (plain.Length > MaxDigits
            || !decimal.TryParse(plain, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal value))
        {
            return plain + unit;
        }

        (decimal scale, string suffix) = unit.ToLowerInvariant() switch
        {
            "%" or "percent" or "per cent" => (1m, "%"),
            "k" or "thousand" => (1_000m, ""),
            "m" or "million" => (1_000_000m, ""),
            "b" or "bn" or "billion" => (1_000_000_000m, ""),
            _ => (1m, ""),
        };
        return (value * scale).ToString("0.############", CultureInfo.InvariantCulture) + suffix;
    }

    // A number not inside a word (the 2 of "EC2"), with the currency and the unit that make it another one.
    [GeneratedRegex(
        @"(?<![\p{L}\p{N}.])(?<currency>[$£€]?)(?<digits>\d+(?:,\d{3})*(?:\.\d+)?|\.\d+)(?:[ ]?(?<unit>%|(?:percent|per cent|thousand|million|billion|bn|[kmb])(?!\p{L})))?",
        RegexOptions.IgnoreCase)]
    private static partial Regex NumberPattern();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex LetterWordPattern();

    [GeneratedRegex(@"(?<!\d )\b(?:thousand|million|billion)s?\b", RegexOptions.IgnoreCase)]
    private static partial Regex BareScalePattern();
}
