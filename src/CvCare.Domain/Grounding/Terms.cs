using System.Text.RegularExpressions;

namespace CvCare.Domain.Grounding;

/// <summary>Finds the words of a text, and which of them name something: a technology, a product, a company.</summary>
internal static partial class Terms
{
    /// <summary>Every word, as written.</summary>
    public static IEnumerable<string> Written(string text) => WordPattern().Matches(text).Select(match => match.Value);

    // Keep word boundaries for phrase searches without allocating a Match and a string for each word.
    public static string Phrase(string text)
    {
        var result = new System.Text.StringBuilder(text.Length + 2).Append(' ');
        foreach (var word in WordPattern().EnumerateMatches(text))
        {
            result.Append(text, word.Index, word.Length).Append(' ');
        }

        return result.Length == 1 ? "  " : result.ToString();
    }

    /// <summary>Every word, in the form words are compared in.</summary>
    public static HashSet<string> Words(string text) =>
        [with(StringComparer.Ordinal), .. Written(text).Select(Normalize)];

    /// <summary>The words that name something, as written: "Kubernetes", ".NET", "C#", "iOS", "S3".</summary>
    public static IEnumerable<string> Named(string text) =>
        WordPattern().Matches(text)
            .Where(match => LooksTechnical(match.Value) || (IsCapitalized(match.Value) && !StartsSentence(text, match)))
            .Select(match => match.Value);

    /// <summary>The words of a name that are its own: "Ruby" and "Rails" of "Ruby on Rails", and all of
    /// "terraform".</summary>
    public static IEnumerable<string> OfName(string name)
    {
        string[] words = [.. Written(name)];
        return words.Length == 1 ? words : words.Where(word => word.Any(char.IsUpper) || LooksTechnical(word));
    }

    /// <summary>Case and a plural's "s" don't make two words different.</summary>
    public static string Normalize(string word)
    {
        string lower = word.ToLowerInvariant();
        return lower.Length > 3 && lower.EndsWith('s') && !lower.EndsWith("ss", StringComparison.Ordinal)
            ? lower[..^1]
            : lower;
    }

    // Capitals, digits or symbols where prose has none, so it is a name wherever it stands in a sentence.
    private static bool LooksTechnical(string word) =>
        word.Any(char.IsLetter)
        && (word[0] == '.'
            || word.AsSpan().ContainsAny('+', '#')
            || word.Any(char.IsDigit)
            || word.Skip(1).Any(char.IsUpper))
        && !Quantities.IsQuantity(word);

    private static bool IsCapitalized(string word) => char.IsUpper(word[0]) && word is not ("I" or "A");

    private static bool StartsSentence(string text, Match word)
    {
        ReadOnlySpan<char> before = text.AsSpan(0, word.Index).TrimEnd(" \t\"'“‘(");
        return before.IsEmpty || ".!?:;•*-–—\r\n".Contains(before[^1]);
    }

    // Letters and digits, with a dot in front (.NET) or inside (Node.js) and symbols after (C#, C++).
    [GeneratedRegex(@"(?:(?<![\p{L}\p{N}])\.)?[\p{L}\p{N}]+(?:\.[\p{L}\p{N}]+)*[+#]*")]
    private static partial Regex WordPattern();
}
