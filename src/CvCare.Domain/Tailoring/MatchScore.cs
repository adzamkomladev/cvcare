using CvCare.Domain.Jobs;

namespace CvCare.Domain.Tailoring;

/// <summary>How much of what a job asks for a CV shows, from 0 to 100. It is counted from the matches by code, never
/// asked of a model: a must-have weighs twice a nice-to-have, and what is shown in part counts for half.</summary>
public static class MatchScore
{
    /// <summary>Null when the advert asks for nothing that could be read. Only a full match is 100.</summary>
    public static int? Of(IReadOnlyList<RequirementMatch> matches)
    {
        int asked = matches.Sum(match => 2 * Weight(match));
        int shown = matches.Sum(match => match.Coverage switch
        {
            Coverage.Strong => 2 * Weight(match),
            Coverage.Partial => Weight(match),
            _ => 0,
        });
        return asked == 0 ? null : 100 * shown / asked;
    }

    private static int Weight(RequirementMatch match) => match.Requirement.Importance is Importance.MustHave ? 2 : 1;
}
