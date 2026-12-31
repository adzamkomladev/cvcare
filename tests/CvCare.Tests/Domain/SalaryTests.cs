using CvCare.Domain.Jobs;

namespace CvCare.Tests.Domain;

public sealed class SalaryTests
{
    [Theory]
    [InlineData("USD 70,000–90,000 annually", Verdict.Meets)]
    [InlineData("USD 50,000 to USD 55,000 per year", Verdict.Conflict)]
    [InlineData("USD 50k–75k yearly", Verdict.Unknown)]
    [InlineData("USD 5,500 monthly", Verdict.Meets)]
    [InlineData("Up to USD 80,000 annually", Verdict.Unknown)]
    [InlineData("GBP 55k/year", Verdict.Unknown)]
    [InlineData("USD 40 per hour", Verdict.Unknown)]
    [InlineData("USD 70k", Verdict.Unknown)]
    [InlineData("$80,000/year", Verdict.Unknown)]
    [InlineData("Starting from USD 65,000 per annum", Verdict.Meets)]
    [InlineData("USD 65k - EUR 72k annually", Verdict.Unknown)]
    [InlineData("Up to: USD 85000/year", Verdict.Unknown)]
    [InlineData("Below USD 85000/year", Verdict.Unknown)]
    [InlineData("USD 75,000,00/year", Verdict.Unknown)]
    [InlineData("Competitive salary", Verdict.Unknown)]
    [InlineData("Estimated USD 90000/year", Verdict.Unknown)]
    [InlineData("USD 75,000/year or USD 60,000 yearly", Verdict.Unknown)]
    public void Only_comparable_explicit_amounts_decide(string text, Verdict expected)
    {
        var actual = SalaryRange.Parse(text)?.Compare(SalaryRange.Parse("USD 60000/year")!) ?? Verdict.Unknown;
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void One_hundred_fifty_amounts_across_currencies_and_periods()
    {
        foreach (var currency in new[] { "GHS", "EUR", "GBP", "USD", "CAD" })
        {
            for (int i = 1; i <= 30; i++)
            {
                var salary = SalaryRange.Parse($"{currency} {i}k/month")!;
                var floor = SalaryRange.Parse($"{currency} 180000/year")!;
                Assert.Equal(i < 15 ? Verdict.Conflict : Verdict.Meets, salary.Compare(floor));
            }
        }
        Assert.Equal(Verdict.Meets, SalaryRange.Parse("€450 per day")!.Compare(
            SalaryRange.Parse("USD 495/day")!, new("EUR", "USD", 1.1m)));
        Assert.Equal(Verdict.Conflict, SalaryRange.Parse("£55k–£65k per year")!.Compare(SalaryRange.Parse("GBP 66k/year")!));
        Assert.Equal(Verdict.Meets, SalaryRange.Parse("GHS 120000/year")!.Compare(SalaryRange.Parse("GHS 10000/month")!));
    }
}
