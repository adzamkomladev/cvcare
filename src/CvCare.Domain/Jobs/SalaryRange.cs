using System.Globalization;
using System.Text.RegularExpressions;

namespace CvCare.Domain.Jobs;

public enum Verdict { Unknown, Meets, Conflict }
public enum PayPeriod { Unspecified, Year, Month, Day, Hour }

/// <summary>One manually approved conversion. Units of the target currency per one unit of the source.</summary>
public sealed record Exchange(string From, string To, decimal Factor)
{
    public bool Valid => Currency(From) && Currency(To) && From != To && Factor is > 0 and <= 1000000;
    private static bool Currency(string value) => value is { Length: 3 } && value.All(char.IsAsciiLetterUpper);
}

public sealed partial record SalaryRange(string Currency, decimal? Minimum, decimal? Maximum, PayPeriod Period)
{
    public bool IsFloor => Minimum is > 0 && Minimum == Maximum && Period != PayPeriod.Unspecified && Currency != "$";

    public Verdict Compare(SalaryRange floor, Exchange? rate = null)
    {
        if (!floor.IsFloor || Currency == "$" || Period == PayPeriod.Unspecified)
        {
            return Verdict.Unknown;
        }

        decimal multiplier = 1;
        if (Currency != floor.Currency)
        {
            if (rate is not { Valid: true } || rate.From != Currency || rate.To != floor.Currency)
            {
                return Verdict.Unknown;
            }
            multiplier = rate.Factor;
        }

        decimal? target = floor.Minimum;
        if (Period != floor.Period)
        {
            if (Period == PayPeriod.Month && floor.Period == PayPeriod.Year)
            {
                multiplier *= 12;
            }
            else if (Period == PayPeriod.Year && floor.Period == PayPeriod.Month)
            {
                target *= 12;
            }
            else
            {
                return Verdict.Unknown;
            }
        }

        return Minimum * multiplier >= target ? Verdict.Meets
            : Maximum * multiplier < target ? Verdict.Conflict : Verdict.Unknown;
    }

    private static string Code(string token) => token.ToUpperInvariant() switch
    {
        "£" => "GBP",
        "€" => "EUR",
        "US$" => "USD",
        "GH₵" => "GHS",
        var other => other,
    };

    public static SalaryRange? Parse(string text)
    {
        if (text.Length > 240 || Uncertain().IsMatch(text))
        {
            return null;
        }
        var match = Amount().Match(text);
        if (!match.Success || match.NextMatch().Success || Incomplete().IsMatch(text[..match.Index]))
        {
            return null;
        }

        string Value(string name) => match.Groups[name].Value;
        string code = Code(Value("currency"));
        if (Value("second").Length > 0 && code != Code(Value("second")))
        {
            return null;
        }

        decimal Number(string name, bool thousands) =>
            decimal.TryParse(Value(name), NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)
                && amount is > 0 and <= 1000000000000 ? amount * (thousands ? 1000 : 1) : 0;

        bool range = Value("high").Length > 0;
        decimal low = Number("low", Value("k").Length > 0 || Value("k2").Length > 0 && Value("low").Length <= 3);
        decimal high = range ? Number("high", Value("k2").Length > 0) : low;
        if (low == 0 || high < low || range && Value("limit").Length > 0)
        {
            return null;
        }

        PayPeriod period = Value("period").ToLowerInvariant() switch
        {
            "year" or "yearly" or "annual" or "annually" or "annum" or "yr" or "pa" => PayPeriod.Year,
            "month" or "monthly" or "mo" => PayPeriod.Month,
            "day" or "daily" => PayPeriod.Day,
            "hour" or "hourly" or "hr" => PayPeriod.Hour,
            _ => PayPeriod.Unspecified,
        };
        string limit = Value("limit").ToLowerInvariant().Trim();
        bool ceiling = limit is "up to" or "maximum" or "max";
        bool starting = !ceiling && (limit.Length > 0 || Value("plus").Length > 0);
        return new(code, ceiling ? null : low, starting ? null : high, period);
    }

    [GeneratedRegex(@"\b(?:up\s+to|at\s+least|from|max(?:imum)?|min(?:imum)?|under|below|over|less than|more than|about)\s*[:=\-]?\s*$|[\d<>]\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Incomplete();

    private const string Codes = @"USD|GBP|EUR|GHS|AUD|CAD|NGN|KES|ZAR|INR|CHF|JPY|SGD|AED|NZD|US\$|GH₵|£|€|\$";
    private const string AmountText = @"(?:\d{1,3}(?:,\d{3})+|\d{1,13})(?:\.\d{1,2})?";

    [GeneratedRegex(@"(?<![\p{L}\d])(?<limit>\b(?:up to|starting (?:at|from)|from|minimum|at least|max(?:imum)?)\s+)?(?<currency>"
        + Codes + @")\s*(?<low>" + AmountText + @")(?<k>k)?(?:\s*(?:-|–|—|to)\s*(?<second>" + Codes
        + @")?\s*(?<high>" + AmountText + @")(?<k2>k)?)?(?<plus>\+)?(?![\d.,]\d|[\p{L}\d])\s*(?:(?:/|per\s+|a\s+)?\s*(?<period>yearly|year|annually|annual|annum|yr|pa|monthly|month|mo|daily|day|hourly|hour|hr)\b)?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 200)]
    private static partial Regex Amount();

    [GeneratedRegex(@"\b(?:estimate[d]?|approximately|depending on location|not disclosed|negotiable only)\b|\d,\d{1,2}\b|\d,\d{4,}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Uncertain();
}
