using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;

namespace CvCare.Domain.Grounding;

/// <summary>Strong experience with one tool cannot supply the adjective for a different tool.</summary>
public static class Proficiency
{
    private static readonly string[] Levels = ["strong", "extensive", "expert", "advanced", "deep", "proficient"];

    public static bool Supported(string text, string name, IReadOnlyList<Fact> evidence)
    {
        foreach (string level in Levels)
        {
            if (JobTerms.Contains(text, level) && !evidence.Any(fact =>
                JobTerms.Contains(fact.Text, name) && JobTerms.Contains(fact.Text, level)))
            {
                return false;
            }
        }

        return true;
    }
}
