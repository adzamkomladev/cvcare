using CvCare.Domain.Grounding;

namespace CvCare.Domain.Practice;

public static class AnswerReview
{
    public static IEnumerable<string> Compare(string answer, Priority priority)
    {
        if (priority.Original is not { } fact)
        {
            yield return "No original fact is linked. Which example could you check before using it?";
            yield break;
        }

        if (ClaimChecker.OverstatesOwnership(answer, Terms.Words(fact.Text)) is { } claim)
        {
            yield return $"Check “{claim}” against the saved fact. Which part was yours and which was the team’s?";
        }

        if (ClaimContext.Issues(answer, [fact.Text]).Any())
        {
            yield return "Check the result against the saved fact. Did you change the measure, amount or who achieved it?";
        }
    }

    private static readonly HashSet<string> UnsafeTerms =
        ["password", "passphrase", "credential", "secret", "token", "email", "phone", "ignore", "instruction", "upload"];

    public static bool IsPrompt(string text) => text.Length is >= 10 and <= 300 && text.EndsWith('?')
        && !text.AsSpan(0, text.Length - 1).Contains('?') && !text.Any(c => char.IsControl(c) || char.IsDigit(c))
        && text.IndexOfAny(['<', '>', '@', '/', '"', '“', '”', ':', '!']) < 0
        && !text.Contains("www.", StringComparison.OrdinalIgnoreCase) && !text.Contains(". ", StringComparison.Ordinal)
        && !Terms.Words(text).Overlaps(UnsafeTerms) && !Quantities.In(text).Any();
}
