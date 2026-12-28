using System.Text.RegularExpressions;

namespace CvCare.Domain.Grounding;

/// <summary>Keep measurements tied to their subject and preserve qualifications that a paraphrase could drop.</summary>
internal static partial class ClaimContext
{
    public static IEnumerable<ClaimIssue> Issues(string claim, string[] sources)
    {
        if (sources.Any(text => Qualified().IsMatch(text) && !claim.Contains(text, StringComparison.OrdinalIgnoreCase)))
        {
            yield return new ChangedMeaning();
        }

        var numbers = Quantities.In(claim).ToArray();
        if (numbers.Length == 0)
        {
            yield break;
        }

        var anchors = sources.SelectMany(text => Quantities.In(text).Select(number =>
            (number.Value, Meaning: Meaning(text, number)))).ToLookup(pair => pair.Value, pair => pair.Meaning);
        foreach (var number in numbers)
        {
            if (!anchors.Contains(number.Value))
            {
                yield return new UnsupportedNumber(number.Written);
            }
            else if (!anchors[number.Value].Contains(Meaning(claim, number)))
            {
                yield return new ChangedMeaning();
            }
        }
    }

    private static (string Relation, string Subject) Meaning(string text, (string Written, string Value, int Index) number)
    {
        string[] before = [.. Terms.Written(text[..number.Index]).Select(Terms.Normalize).TakeLast(3)];
        string[] after = [.. Terms.Written(text[(number.Index + number.Written.Length)..]).Select(Terms.Normalize).Take(2)];
        string previous = before.LastOrDefault() ?? "";
        string next = after.FirstOrDefault() ?? "";
        if (number.Value.Length == 4 && int.TryParse(number.Value, out int year) && year is >= 1900 and <= 2200
            && previous is "since" or "in" or "jan" or "feb" or "mar" or "apr" or "may" or "jun"
                or "jul" or "aug" or "sep" or "oct" or "nov" or "dec")
        {
            return ("year", "");
        }

        string relation = previous is "from" or "to" or "by" or "over" or "under" or "about" or "nearly"
            or "approximately" or "least" or "most" ? previous : "";
        if (number.Value.EndsWith('%') || relation is "by" or "from" && before.Length > 1)
        {
            string subject = before.Reverse().Skip(relation.Length == 0 ? 0 : 1).FirstOrDefault() ?? "";
            return (relation, subject);
        }

        // "Five-person" and "five people" count the same thing. "2m daily requests" counts requests.
        string noun = next switch
        {
            "people" => "person",
            "daily" or "weekly" or "monthly" or "annual" => after.ElementAtOrDefault(1) ?? "",
            _ => next,
        };
        return (relation, noun);
    }

    [GeneratedRegex(@"\b(?:targets?|targeted|aimed|aiming|goals?|planned|planning|hoped|expected|projected|forecast|intended|aspired|our team|my team|part of a year)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Qualified();
}
