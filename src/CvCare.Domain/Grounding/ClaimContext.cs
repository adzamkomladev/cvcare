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

    private readonly record struct Measurement(string Relation, string Subject, string Direction = "", string Unit = "");

    private static Measurement Meaning(string text, (string Written, string Value, int Index) number)
    {
        // Bound the work per quantity even when a provider returns a long list of numbers.
        string prefix = text[Math.Max(0, number.Index - 240)..number.Index];
        int end = number.Index + number.Written.Length;
        string[] before = [.. Terms.Written(prefix[(prefix.LastIndexOfAny([';', '!', '?', '\n']) + 1)..])
            .Select(Terms.Normalize).TakeLast(16)];
        string[] after = [.. Terms.Written(text[end..Math.Min(text.Length, end + 96)]).Take(2).Select(Terms.Normalize)];
        string previous = before.LastOrDefault() ?? "";
        string next = after.FirstOrDefault() ?? "";
        if (number.Value.Length == 4 && int.TryParse(number.Value, out int year) && year is >= 1900 and <= 2200
            && previous is "since" or "in" or "jan" or "feb" or "mar" or "apr" or "may" or "jun"
                or "jul" or "aug" or "sep" or "oct" or "nov" or "dec")
        {
            return new("year", "");
        }

        string relation = previous is "from" or "to" or "by" or "over" or "under" or "about" or "nearly"
            or "approximately" or "least" or "most" ? previous : "";
        if (number.Value.EndsWith('%') || relation is "by" or "from" or "to")
        {
            int index = before.Length - (relation.Length == 0 ? 1 : 2);
            // Both ends of "build time from 8 ms to 3 ms" describe build time.
            int from = Array.LastIndexOf(before, "from");
            if (relation == "to" && from >= 1)
            {
                index = from - 1;
            }

            string subject = index < 0 ? "" : before[index];
            if (index > 0 && subject is "time" or "rate" or "cost" or "speed" or "volume")
            {
                string modifier = before[index - 1];
                if (modifier != "and" && Direction(modifier) == "")
                {
                    subject = $"{(modifier == "deployment" ? "deploy" : modifier)} {subject}";
                }
            }

            string direction = before.Reverse().Select(Direction).FirstOrDefault(d => d.Length > 0) ?? "";
            return new(relation, subject, direction, number.Value.EndsWith('%') ? "" : next);
        }

        // "Five-person" and "five people" count the same thing. "2m daily requests" counts requests.
        string noun = next switch
        {
            "people" => "person",
            "daily" or "weekly" or "monthly" or "annual" => after.ElementAtOrDefault(1) ?? "",
            _ => next,
        };
        return new(relation, noun);
    }

    private static string Direction(string word) => word switch
    {
        "cut" or "cutting" or "reduce" or "reduced" or "reducing" or "reduction" or "lowered"
            or "decreased" or "decrease" or "dropped" or "fell" => "down",
        "increase" or "increased" or "increasing" or "raised" or "grew" or "grown" or "rose" or "boosted" => "up",
        _ => "",
    };

    [GeneratedRegex(@"\b(?:targets?|targeted|aimed|aiming|goals?|planned|planning|hoped|expected|projected|forecast|intended|aspired|our team|my team|part of (?:a|the|one) (?:day|week|month|quarter|year))\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Qualified();
}
