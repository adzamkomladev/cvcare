using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class SharingTests
{
    [Fact]
    public async Task A_gateway_is_visible_before_sharing_facts_or_pictures()
    {
        using TemporaryFolder folder = new();
        await folder.PrepareAsync(TestContext.Current.CancellationToken);
        ScriptedModel model = ScriptedModel.Working();
        OneModel providers = new(model) { ClaudeGateway = new Uri("https://gateway.example:8443/private/path") };
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, providers: providers);
        host.Press("Tailor a CV", Role.Tab);
        host.Press("Review what will be sent");
        Assert.NotEmpty(host.FindAll("The advert and checked items go to Claude via https://gateway.example:8443. Unchecked items stay out of this CV."));
        host.TextInput.ClipboardImage = SamplePicture.Header();
        host.Click("Job advert", Role.TextField);
        host.Key(Keys.V, KeyModifiers.Ctrl);
        host.Settle();
        Assert.NotEmpty(host.FindAll("Review screenshots for Claude via https://gateway.example:8443"));
        host.Press("Remove");
        Assert.Empty(host.FindAll("Send screenshots"));
        Assert.Empty(model.Requests);
    }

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
