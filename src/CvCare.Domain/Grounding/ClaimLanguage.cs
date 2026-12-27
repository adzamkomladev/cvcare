namespace CvCare.Domain.Grounding;

/// <summary>Allow connective prose and a small set of paraphrases. New content words require evidence,
/// including lower-case tools and words at the beginning of a sentence.</summary>
internal static class ClaimLanguage
{
    private static readonly HashSet<string> Connectives =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "a", "an", "the", "my", "I", "who", "to", "as", "at", "on", "of", "by", "for", "in", "from", "has",
        "have", "had", "am", "is", "was", "were", "with", "that", "across", "and", "or", "through", "using", "since",
        "per", "each", "over", "into", "within", "during", "which", "while", "including", "worked", "working",
        "experience", "background", "part", "helped", "helping", "contributed",
        "contributing", "based", "hands", "percent", "cent", "person",
    ];

    private static readonly string[][] Families =
    [
        ["move", "moved", "moving", "migration", "migrate", "migrated", "migrating"],
        ["cut", "cutting", "reduce", "reduced", "reducing", "reduction", "lowered"],
        ["build", "built", "building", "develop", "developed", "developing"],
        ["deploy", "deployment", "deployed", "deploying"],
        ["handle", "handled", "handling", "serve", "served", "serving"],
        ["day", "daily"], ["month", "monthly"], ["week", "weekly"], ["year", "annual", "annually"],
        ["led", "lead", "managed", "managing", "manager", "leading"],
    ];

    public static bool InVoice(string text, bool summary)
    {
        string first = Terms.Written(text).FirstOrDefault()?.ToLowerInvariant() ?? "";
        if (summary)
        {
            return first is "i" or "my";
        }

        // Catch third-person openings such as "Builds" and "Manages", but allow "Assess" and "Process".
        return first is not ("" or "the" or "candidate" or "he" or "she" or "they" or "his" or "her" or "their")
            && !Terms.Written(text).Take(5).Contains("who", StringComparer.OrdinalIgnoreCase)
            && (!first.EndsWith('s') || first.EndsWith("ss", StringComparison.Ordinal));
    }

    public static IEnumerable<string> Unsupported(string claim, HashSet<string> evidence)
    {
        foreach (string word in Terms.Written(claim).DistinctBy(Terms.Normalize))
        {
            string normal = Terms.Normalize(word);
            if (evidence.Contains(normal) || Connectives.Contains(word) || !word.Any(char.IsLetter)
                || Quantities.IsQuantity(word) || Quantities.In(word).Any())
            {
                continue;
            }

            if (!Families.Any(family => family.Contains(normal) && evidence.Overlaps(family)))
            {
                yield return word;
            }
        }
    }
}
