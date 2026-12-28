using CvCare.Domain.Grounding;

namespace CvCare.Domain.Jobs;

/// <summary>Match whole terms. In particular, C, C# and C++ are three different skills.</summary>
public static class JobTerms
{
    private static readonly HashSet<string> Common =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "a", "and", "are", "as", "at", "an", "be", "by", "for", "from", "have", "in", "is", "of", "on",
        "or", "the", "to", "we", "who", "you", "your", "our", "with", "will", "has", "that", "this", "it",
        "plus", "looking", "experience", "preferred", "must", "required", "wanted", "using", "years", "knowledge",
        "skills", "work", "ability", "strong", "good", "need", "needs", "nice", "requirements", "can", "seeks",
        "run", "use", "used", "build", "building", "develop", "developing", "including", "understanding",
        "team", "working", "proficiency", "familiarity", "background", "hands", "preferably",
    ];

    public static string[] Keywords(string text) =>
        [.. Terms.Written(text).Where(word => !Common.Contains(word) && word.Any(char.IsLetter))
            .Distinct(StringComparer.OrdinalIgnoreCase)];

    internal static string Phrase(string text) => $" {string.Join(' ', Terms.Written(text))} ";

    public static bool Contains(string text, string name) =>
        Phrase(name) is { Length: > 2 } sought && Phrase(text).Contains(sought, StringComparison.OrdinalIgnoreCase);

    public static bool Overlaps(string text, string evidence) =>
        Keywords(text).Select(Terms.Normalize).Any(Terms.Words(evidence).Contains);
}
