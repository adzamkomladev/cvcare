using CvCare.Application.Export;
using CvCare.Application.Tailoring;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class MeaningTests
{
    [Theory]
    [InlineData("Reduced latency by 20% and costs by 5%.", "Reduced latency by 5% and costs by 20%.")]
    [InlineData("Reduced latency by 20% and increased sales by 5%.", "Increased latency by 20% and reduced sales by 5%.")]
    [InlineData("Cut build time by 20% and deploy time by 5%.", "Cut build time by 5% and deploy time by 20%.")]
    [InlineData("Cut build time from 8 ms to 3 ms and deploy time from 7 ms to 4 ms.",
        "Cut build time from 8 ms to 4 ms and deploy time from 7 ms to 3 ms.")]
    [InlineData("Managed 5 engineers for part of a month.", "Managed 5 engineers for a month.")]
    [InlineData("Reduced latency from 120 ms to 90 ms.", "Reduced latency from 90 ms to 120 ms.")]
    [InlineData("Target was to reduce costs by 20%.", "Reduced costs by 20%.")]
    [InlineData("Managed 3 to 5 engineers.", "Managed over 5 engineers.")]
    [InlineData("Managed 5 engineers for part of a year.", "Managed 5 engineers for a year.")]
    [InlineData("Our team built a payment gateway.", "Built a payment gateway.")]
    [InlineData("Helped move 12 services to Kubernetes", "Moved 2 million services to Kubernetes")]
    public async Task A_change_of_meaning_cannot_reach_markdown_even_after_repair(string source, string proposed)
    {
        Achievement fact = Sample.Migration with { Text = source };
        CareerProfile profile = Sample.Profile with { Roles = [Sample.Acme with { Achievements = [fact, Sample.Billing] }] };
        ScriptedModel model = ScriptedModel.Working()
            .On(ScriptedModel.WriteSummary, """{"claims":[]}""")
            .On(ScriptedModel.WriteRole, $$"""{"claims":[{"text":"{{proposed}}","factIds":["a1","a2"]}]}""")
            .On(ScriptedModel.Repair, $$"""{"claims":[{"number":1,"text":"{{proposed}}","factIds":["a1","a2"]}]}""");
        var result = await new CvTailor(model).TailorAsync(profile, new JobPosting(Sample.AdvertText),
            _ => { }, TestContext.Current.CancellationToken);
        Assert.True(result is TailoredJob);
        if (result is TailoredJob job)
        {
            Assert.DoesNotContain(proposed, Editions.Markdown(job.Cv));
            Assert.Equal(LineOrigin.Original, job.Cv.Roles.Single().Lines[0].Origin);
            Assert.Equal(1, model.CountOf(ScriptedModel.Repair));
        }
    }

    [Theory]
    [InlineData("[]", "I have never used Terraform", 0)]
    [InlineData("[\"Terraform\"]", "I have never used Terraform", 0)]
    [InlineData("[]", "Used Terraform", 100)]
    public async Task Negative_evidence_gets_no_credit_even_without_named_terms(string names, string text, int score)
    {
        CareerProfile profile = Sample.Profile with
        {
            Roles = [Sample.Acme with { Achievements = [Sample.Migration with { Text = text }] }],
        };
        ScriptedModel model = ScriptedModel.Working().On(ScriptedModel.ReadJob, $$"""
            {"title":"Engineer","company":"Globex","requirements":[
              {"text":"Terraform","quote":"Terraform is a plus","names":{{names}},"importance":"NiceToHave"}]}
            """).On(ScriptedModel.Match, """{"matches":[{"requirementId":"q1","coverage":"Strong","factIds":["a1"]}]}""");
        var result = await new CvTailor(model).TailorAsync(profile, new JobPosting(Sample.AdvertText),
            _ => { }, TestContext.Current.CancellationToken);
        Assert.True(result is TailoredJob job && job.Cv.Score == score);
    }
}
