using CvCare.Application.Ai;
using CvCare.Application.Tailoring;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class WritingTests
{
    [Fact]
    public async Task The_summary_is_repaired_into_the_candidates_voice()
    {
        ScriptedModel model = ScriptedModel.Working()
            .On(ScriptedModel.WriteSummary, """{"claims":[{"text":"Engineer who moves services","factIds":["a1"]}]}""")
            .On(ScriptedModel.Repair, """
                {"claims":[{"number":1,"text":"I am a backend engineer at Acme.","factIds":["r1"]}]}
                """);

        TailoredCv cv = await RunAsync(model);
        CvLine line = Assert.Single(cv.Summary);
        Assert.Equal("I am a backend engineer at Acme.", line.Text);
        Assert.Equal(LineOrigin.Tailored, line.Origin);
        Assert.Contains("first person", model.Requests.Single(r => r.Instructions.Contains(ScriptedModel.Repair)).Input);
    }

    [Fact]
    public async Task Third_person_rewrites_and_repairs_fall_back_to_the_users_own_words()
    {
        ScriptedModel model = ScriptedModel.Working()
            .On(ScriptedModel.WriteSummary, """{"claims":[{"text":"Has experience in Kubernetes","factIds":["a1"]}]}""")
            .On(ScriptedModel.WriteRole, """{"claims":[{"text":"Builds billing APIs","factIds":["a2"]}]}""")
            .On(ScriptedModel.Repair, """{"claims":[{"number":1,"text":"Builds billing APIs","factIds":["a2"]}]}""");

        TailoredCv cv = await RunAsync(model);
        Assert.Equal(Sample.Profile.Summary, Assert.Single(cv.Summary).Text);
        Assert.Contains(cv.Roles[0].Lines, line => line.Text == Sample.Billing.Text);
        Assert.All(cv.Roles.SelectMany(r => r.Lines), line => Assert.Equal(LineOrigin.Original, line.Origin));
    }

    [Theory]
    [InlineData(Detail.Concise, 1, 2)]
    [InlineData(Detail.Balanced, 2, 3)]
    [InlineData(Detail.Detailed, 3, 3)]
    public async Task The_chosen_length_also_limits_a_wordy_response(Detail detail, int summary, int bullets)
    {
        ScriptedModel model = ScriptedModel.Working()
            .On(ScriptedModel.WriteSummary, """
                {"claims":[{"text":"I am a backend engineer.","factIds":["r1"]},
                {"text":"I built a billing API.","factIds":["a2"]},
                {"text":"I helped move services to Kubernetes.","factIds":["a1"]}]}
                """)
            .On(ScriptedModel.WriteRole, """
                {"claims":[{"text":"Built a billing API","factIds":["a2"]},
                {"text":"Helped move services to Kubernetes","factIds":["a1"]},
                {"text":"Cut deploy time by 40%","factIds":["a1"]}]}
                """);
        TailoredCv cv = await RunAsync(model, new TailoringOptions(Detail: detail));
        Assert.Equal(summary, cv.Summary.Count);
        Assert.Equal(bullets, cv.Roles[0].Lines.Count);
    }

    private static async Task<TailoredCv> RunAsync(ScriptedModel model, TailoringOptions? options = null)
    {
        TailoringResult result = await new CvTailor(model, options).TailorAsync(Sample.Profile,
            new JobPosting(Sample.AdvertText), _ => { }, TestContext.Current.CancellationToken);
        return result switch
        {
            TailoredJob job => job.Cv,
            AiFailure failure => throw new InvalidOperationException(failure.Message),
        };
    }
}
