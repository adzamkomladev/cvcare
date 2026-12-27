using CvCare.Application.Tailoring;
using CvCare.Domain.Common;
using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class MatchingTests
{
    [Theory]
    [InlineData("Go and Kubernetes experience")]
    [InlineData("Services on kubernetes")]
    [InlineData("C++ and C# and .NET")]
    [InlineData("Team and proficiency")]
    public void Indexed_matches_preserve_term_rules_and_profile_order(string line)
    {
        FactBook book = FactBook.From(Sample.Profile);
        Citation[] expected = [.. book.All.Where(f => JobTerms.Overlaps(line, f.Text)).Select(Citation.Of)];
        Assert.Equal(expected, new EvidenceIndex(book).Find(JobTerms.Keywords(line)));
    }

    [Fact]
    public void Matching_many_requirements_does_not_retokenize_every_fact_for_every_line()
    {
        CareerProfile profile = Sample.Profile with
        {
            Skills = [.. Enumerable.Range(1, 150).Select(i => new Skill(FactId.New(), $"Tool{i}"))],
        };
        JobPosting job = new(string.Join('\n', Enumerable.Range(1, 80).Select(i => $"Experience with Tool{i} required")));
        CancellationToken token = TestContext.Current.CancellationToken;
        OfflineTailor.Tailor(profile, job, token);
        long before = GC.GetAllocatedBytesForCurrentThread();
        TailoringResult result = OfflineTailor.Tailor(profile, job, token);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(result is TailoredJob { Cv.Matches.Count: 80 });
        Assert.True(allocated < 5_000_000, $"One local match allocated {allocated} bytes.");
    }
}
