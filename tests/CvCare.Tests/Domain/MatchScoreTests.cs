using CvCare.Domain.Common;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;

namespace CvCare.Tests.Domain;

public sealed class MatchScoreTests
{
    [Fact]
    public void Must_haves_weigh_double_and_a_part_counts_for_half()
    {
        Assert.Equal(66, MatchScore.Of([Must(Coverage.Strong), Nice(Coverage.None)]));
        Assert.Equal(33, MatchScore.Of([Must(Coverage.Partial), Nice(Coverage.None)]));
        Assert.Equal(33, MatchScore.Of([Must(Coverage.None), Nice(Coverage.Strong)]));
    }

    [Fact]
    public void Only_a_full_match_is_a_hundred()
    {
        RequirementMatch[] nearly = [.. Enumerable.Repeat(Must(Coverage.Strong), 200), Nice(Coverage.Partial)];
        Assert.Equal(99, MatchScore.Of(nearly));
        Assert.Equal(100, MatchScore.Of([Must(Coverage.Strong), Nice(Coverage.Strong)]));
        Assert.Equal(0, MatchScore.Of([Must(Coverage.None)]));
    }

    [Fact]
    public void An_advert_that_asks_for_nothing_has_no_score() => Assert.Null(MatchScore.Of([]));

    private static RequirementMatch Must(Coverage coverage) => Match(Importance.MustHave, coverage);
    private static RequirementMatch Nice(Coverage coverage) => Match(Importance.NiceToHave, coverage);

    private static RequirementMatch Match(Importance importance, Coverage coverage) =>
        new(new Requirement(new RequirementId("q"), "Go", "Go", ["Go"], importance), coverage, []);
}
