using CvCare.Application.Ai;
using CvCare.Application.Tailoring;
using CvCare.Domain.Jobs;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class AdvertAnalysisTests
{
    [Fact]
    public async Task Only_an_unchanged_validated_advert_can_skip_the_first_stage()
    {
        AdvertAnalysis cache = new();
        ScriptedModel model = ScriptedModel.Working();
        JobPosting ad = new(Sample.AdvertText);
        CvTailor tailor = new(model, analysis: cache);
        CancellationToken token = TestContext.Current.CancellationToken;
        await tailor.TailorAsync(Sample.Profile, ad, _ => { }, token);
        await tailor.TailorAsync(Sample.Profile with { Skills = [] }, ad, _ => { }, token);
        Assert.Equal(1, model.CountOf(ScriptedModel.ReadJob));
        Assert.Equal(2, model.CountOf(ScriptedModel.Match));
        Assert.Equal(2, model.CountOf(ScriptedModel.WriteSummary));
        CvTailor other = new(model, new TailoringOptions(Effort.High), cache);
        await other.TailorAsync(Sample.Profile, ad, _ => { }, token);
        await other.TailorAsync(Sample.Profile, new JobPosting(ad.Text + " Updated."), _ => { }, token);
        Assert.Equal(3, model.CountOf(ScriptedModel.ReadJob));
    }
}
