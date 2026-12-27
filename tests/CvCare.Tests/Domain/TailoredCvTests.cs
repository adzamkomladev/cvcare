using CvCare.Domain.Common;
using CvCare.Domain.Evidence;
using CvCare.Domain.Tailoring;
using CvCare.Tests.Support;

namespace CvCare.Tests.Domain;

public sealed class TailoredCvTests
{
    [Fact]
    public void What_is_shown_in_part_counts_as_shown_but_not_in_full()
    {
        RequirementMatch Match(Coverage coverage) => new(Sample.Requirements[0], coverage, []);
        TailoredCv cv = Sample.Cv with { Matches = [Match(Coverage.Strong), Match(Coverage.Partial), Match(Coverage.None)] };

        Assert.Equal(2, cv.Shown);
        Assert.Equal(1, cv.ShownInFull);
    }

    [Fact]
    public void Evidence_that_was_left_off_the_cv_is_kept_but_does_not_count()
    {
        RequirementMatch match = new(Sample.Requirements[0], Coverage.Strong, [new Citation(new FactId("left-off"), "Left off")]);
        TailoredCv cv = (Sample.Cv with { Matches = [match] }).CountingOnlyWhatItShows();

        Assert.Equal(0, cv.Score);
        Assert.Equal(match.Evidence, Assert.Single(cv.Matches).Evidence);
    }
}
