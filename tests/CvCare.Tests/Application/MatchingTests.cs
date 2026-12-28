using CvCare.Application.Tailoring;
using CvCare.Domain.Common;
using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class MatchingTests
{
    [Fact]
    public void Shared_terms_do_not_repeat_phrase_preparation_for_each_citation()
    {
        CareerProfile profile = Sample.Profile with
        {
            Roles = [Sample.Acme with
            {
                Achievements = [.. Enumerable.Range(1, 50).Select(i =>
                    new Achievement(new FactId($"t{i}"), $"Maintained Kubernetes service {i} in production"))],
            }],
            Skills = [],
        };
        JobPosting job = new(string.Join('\n', Enumerable.Range(1, 30).Select(i => $"Kubernetes deployment for product {i}")));
        CancellationToken token = TestContext.Current.CancellationToken;
        OfflineTailor.Tailor(profile, job, token);
        long before = GC.GetAllocatedBytesForCurrentThread();
        TailoringResult result = OfflineTailor.Tailor(profile, job, token);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(result is TailoredJob tailored && tailored.Cv.Matches.Sum(m => m.Evidence.Count) == 1500);
        Assert.True(bytes < 2_000_000, $"Allocated {bytes} bytes.");
    }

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
    public async Task Evidence_against_a_skill_does_not_show_it()
    {
        Achievement denial = new(new FactId("x1"), "I have never used Terraform");
        CareerProfile profile = Sample.Profile with { Roles = [Sample.Acme with { Achievements = [.. Sample.Acme.Achievements, denial] }] };
        ScriptedModel model = ScriptedModel.Working().On(ScriptedModel.Match,
            """{"matches":[{"requirementId":"q2","coverage":"Strong","factIds":["x1"]}]}""");
        CancellationToken token = TestContext.Current.CancellationToken;

        TailoringResult asked = await new CvTailor(model).TailorAsync(profile, new JobPosting(Sample.AdvertText), _ => { }, token);
        TailoringResult local = OfflineTailor.Tailor(profile, new JobPosting("Terraform required"), token);

        Assert.True(asked is TailoredJob { Cv: var cv } && cv.Matches.All(match => match.Coverage is Coverage.None));
        Assert.True(local is TailoredJob { Cv: { Score: 0, Estimated: true } });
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
