using CvCare.Domain.Common;

namespace CvCare.Tests.Domain;

public sealed class PeriodTests
{
    [Theory]
    [InlineData("2021-03", "2023-11", "Mar 2021 – Nov 2023")]
    [InlineData(" 2021-03 ", "", "Mar 2021 – Present")]
    public void Months_are_read_and_shown(string start, string end, string shown) =>
        Assert.Equal(shown, Period.TryParse(start, end)?.ToString());

    [Theory]
    [InlineData("", "")]
    [InlineData("2021", "")]
    [InlineData("2021-13", "")]
    [InlineData("2021-03", "soon")]
    [InlineData("2021-03", "2020-03")]
    public void What_is_not_a_period_is_not_read(string start, string end) =>
        Assert.Null(Period.TryParse(start, end));
}
