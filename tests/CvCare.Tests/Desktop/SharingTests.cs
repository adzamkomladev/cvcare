using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class SharingTests
{
    [Fact]
    public async Task Excluded_facts_never_reach_any_stage_even_on_repair()
    {
        using TemporaryFolder folder = new();
        await folder.PrepareAsync(TestContext.Current.CancellationToken);
        ScriptedModel model = ScriptedModel.Working().On(ScriptedModel.WriteRole,
            """{"claims":[{"text":"Invented a fact","factIds":["a1"]}]}""");
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, providers: new OneModel(model));
        host.Press("Tailor a CV", Role.Tab);
        host.Click("Job advert", Role.TextField);
        host.Type(Sample.AdvertText);
        host.Settle();
        host.Press("Review what will be sent");
        host.Press(Sample.Billing.Text, Role.Checkbox);
        host.Press(Sample.Profile.Summary, Role.Checkbox);
        host.Press("Tailor my CV");
        host.WaitForCv();
        Assert.True(model.CountOf(ScriptedModel.Repair) > 0);
        Assert.All(model.Requests, request =>
        {
            Assert.DoesNotContain(Sample.Billing.Text, request.Input);
            Assert.DoesNotContain(Sample.Profile.Summary, request.Input);
            Assert.DoesNotContain(Sample.Profile.Contact.Email, request.Input);
        });
    }
}
