using CvCare.Application.Ai;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class TailoringTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private const string Example = "Helped use Terraform for the billing API";

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Adding_evidence_to_a_saved_gap_retains_the_original_and_updates_the_chosen_role()
    {
        ProfileStore profiles = new(_folder.Data);
        await profiles.SaveAsync(Sample.Profile, Token);
        ApplicationStore store = new(_folder.Data);
        JobApplication first = JobApplication.Start(new JobPosting(Sample.AdvertText), Sample.Brief,
            Sample.Cv, DateTimeOffset.UnixEpoch) with { Notes = "Keep my notes" };
        await store.SaveAsync(first, Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts);
        host.Click("Applications", Role.Tab);
        host.Settle();
        host.Click("Open the CV for Platform engineer", Role.Button);
        host.Settle();
        host.Click("Add evidence", Role.Button);
        host.Settle();
        host.Click("Where did you do this?", Role.ComboBox);
        host.Settle();
        host.Click($"Support lead at Initech ({Sample.Initech.Period})", Role.Option);
        host.Settle();
        host.Click("Your evidence", Role.TextField);
        host.Type(Example);
        host.Settle();
        Assert.Empty(host.Check());
        host.Click("Save & tailor again", Role.Button);
        host.WaitFor(() => host.FindAll("Save application").Count > 0);
        host.Settle();
        Assert.Empty(host.Check());
        var saved = await profiles.LoadAsync(Token);
        Assert.Equal(Example, saved.Roles[1].Achievements[^1].Text);
        Assert.DoesNotContain(saved.Roles[0].Achievements, a => a.Text == Example);
        JobApplication original = Assert.Single((await store.ListAsync(Token)).Applications);
        Assert.Equal("Keep my notes", original.Notes);
        Assert.Equal(Coverage.None, Assert.Single(original.Cv.Matches).Coverage);
        Assert.NotEmpty(host.FindAll(Example));
    }

    [Fact]
    public async Task An_edited_profile_is_never_replaced_by_a_gap_and_unsaved_evidence_is_protected()
    {
        ProfileStore profiles = new(_folder.Data);
        await profiles.SaveAsync(Sample.Profile with { Roles = [Sample.Acme] }, Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts);
        host.Click("Edit details", Role.Button);
        host.Settle();
        host.Click("Headline", Role.TextField);
        host.Type(" revised");
        Start(host, "Terraform required");
        host.Click("Add evidence", Role.Button);
        host.Settle();
        host.Click("Your evidence", Role.TextField);
        host.Type(Example);
        host.Settle();
        host.Click("Save & tailor again", Role.Button);
        host.Settle();
        Assert.NotEmpty(host.FindAll("Finish and save your profile edits first. Your examples are still here."));
        Assert.DoesNotContain((await profiles.LoadAsync(Token)).Roles[0].Achievements, a => a.Text == Example);
        host.Click("Back", Role.Button);
        host.Settle();
        Assert.NotEmpty(host.FindAll("Discard unsaved evidence?"));
    }

    [Fact]
    public async Task A_failed_revision_keeps_the_previous_cv_and_saves_the_example_only_once()
    {
        ProfileStore profiles = new(_folder.Data);
        await profiles.SaveAsync(Sample.Profile with { Roles = [Sample.Acme] }, Token);
        await new PreferencesStore(_folder.Data).SaveAsync(
            new Preferences { Connection = Connection.Default(Provider.Claude) }, Token);
        ScriptedModel model = ScriptedModel.Working();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: new Fixture(model));
        Start(host, Sample.AdvertText);
        model.On(ScriptedModel.Match, new AiFailure(AiFailureReason.Busy, "Try later."),
            new ModelAnswer("""{"matches":[]}"""));
        host.Click("Add evidence", Role.Button);
        host.Settle();
        host.Click("Your evidence", Role.TextField);
        host.Type(Example);
        host.Settle();
        host.Click("Save & tailor again", Role.Button);
        host.WaitFor(() => host.FindAll("Try later.").Count > 0);
        host.Settle();
        Assert.NotEmpty(host.FindAll("Not shown"));
        Assert.NotEmpty(host.FindAll("Your CV"));
        host.Click("Tailor again", Role.Button);
        host.WaitFor(() => host.FindAll("Partly").Count > 0);
        host.Settle();
        Assert.Single((await profiles.LoadAsync(Token)).Roles[0].Achievements, a => a.Text == Example);
        Assert.NotEmpty(host.FindAll(Example));
        Assert.Empty(host.Check());
    }

    [Fact]
    public async Task Writing_choices_apply_to_the_initial_run_and_a_revision()
    {
        await new ProfileStore(_folder.Data).SaveAsync(Sample.Profile with { Roles = [Sample.Acme] }, Token);
        await new PreferencesStore(_folder.Data).SaveAsync(
            new Preferences { Connection = Connection.Default(Provider.Claude) }, Token);
        ScriptedModel model = ScriptedModel.Working();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: new Fixture(model));
        Start(host, Sample.AdvertText, ai: true);
        Assert.NotEmpty(model.Requests);
        Assert.All(model.Requests, request => Assert.Equal(Effort.High, request.Effort));
        Assert.Contains(model.Requests, r => r.Instructions.Contains("one short sentence"));
        model.Requests.Clear();
        host.Click("Writing options", Role.Button);
        host.Settle();
        host.Click("Low", Role.RadioButton);
        host.Click("Detailed", Role.RadioButton);
        host.Click("Highlight these facts", Role.Checkbox);
        host.Settle();
        host.Click("Tailor again", Role.Button);
        host.WaitFor(() => model.CountOf(ScriptedModel.WriteRole) > 0 && host.FindAll("Save application").Count > 0);
        host.Settle();
        Assert.All(model.Requests, request => Assert.Equal(Effort.Low, request.Effort));
        Assert.Contains(model.Requests, r =>
            r.Instructions.Contains("six bullets") && r.Input.Contains("<priority_ids>"));
        Assert.Empty(host.Check());
    }

    private static void Start(HeadlessHost host, string advert, bool ai = false)
    {
        host.Click("Tailor a CV", Role.Tab);
        host.Settle();
        host.Click("Job advert", Role.TextField);
        host.Type(advert);
        host.Settle();
        if (ai)
        {
            host.Click("High", Role.RadioButton);
            host.Click("Concise", Role.RadioButton);
            host.Settle();
        }

        host.Click("Tailor my CV", Role.Button);
        host.WaitFor(() => host.FindAll("Save application").Count > 0);
        host.Settle();
    }

    private sealed class Fixture(ILanguageModel model) : IProviders
    {
        public IChatAccount? Account => null;
        public IApiKeyStore Keys(Connection connection) => new FakeKeys("fixture");
        public ILanguageModel Connect(Connection connection) => model;
    }
}
