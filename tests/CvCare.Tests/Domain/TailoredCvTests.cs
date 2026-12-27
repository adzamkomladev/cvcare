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
}
