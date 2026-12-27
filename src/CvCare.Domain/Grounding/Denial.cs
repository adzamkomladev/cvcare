using System.Text.RegularExpressions;

namespace CvCare.Domain.Grounding;

/// <summary>Whether a sentence says that something is not so. "I have never used Rust" holds every word of "Used Rust",
/// and is evidence against it.</summary>
public static partial class Denial
{
    public static bool In(string text) => Words().IsMatch(text.Replace('’', '\''));

    [GeneratedRegex("""
        \b(?:never|cannot|\w+n't|(?:do|did|does|have|has|was|is|could|would|ca)nt)\b
        |\bnot\b(?!\ (?:only|just|to\ mention)\b)
        |\bno\ (?:\w+\ ){0,2}(?:experience|knowledge|training|skills?)\b
        """, RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant)]
    private static partial Regex Words();
}
