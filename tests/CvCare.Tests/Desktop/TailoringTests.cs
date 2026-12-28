using CvCare.Application.Ai;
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
    public async Task Evidence_for_a_saved_cv_is_saved_by_itself_and_goes_in_when_it_is_tailored_again()
    {
        ProfileStore profiles = new(_folder.Data);
        await profiles.SaveAsync(Sample.Profile, Token);
        ApplicationStore store = new(_folder.Data);
        JobApplication first = JobApplication.Start(new JobPosting(Sample.AdvertText), Sample.Brief,
            Sample.Cv, DateTimeOffset.UnixEpoch) with
        { Notes = "Keep my notes" };
        await store.SaveAsync(first, Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts);
        host.Press("Applications", Role.Tab);
        host.Press("Open the CV for Platform engineer");
        host.Press(TailoringSteps.AddTo("Terraform is a plus"));
        host.Press("Where did you do this?", Role.ComboBox);
        host.Press($"Support lead at Initech ({Sample.Initech.Period})", Role.Option);
        host.Click("Your evidence", Role.TextField);
        host.Type(Example);
        host.Settle();
        Assert.Empty(host.Check());
        host.Press("Save");
        Assert.NotEmpty(host.FindAll("Saved to your profile"));
        Assert.NotEmpty(host.FindAll("1 addition ready"));
        Assert.Equal(Example, (await profiles.LoadAsync(Token)).Roles[1].Achievements[^1].Text);

        host.Press("Re-tailor CV");
        host.WaitForCv();
        Assert.Empty(host.Check());
        Assert.NotEmpty(host.FindAll(Example));
        JobApplication original = Assert.Single((await store.ListAsync(Token)).Applications);
        Assert.Equal("Keep my notes", original.Notes);
        Assert.Equal(Coverage.None, Assert.Single(original.Cv.Matches).Coverage);
    }

    [Fact]
    public async Task Several_pieces_of_evidence_are_saved_one_by_one_and_need_one_run()
    {
        ProfileStore profiles = new(_folder.Data);
        await _folder.PrepareAsync(Token);
        ScriptedModel model = ScriptedModel.Working();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: new OneModel(model));
        model.On(ScriptedModel.Match, """{"matches":[]}""");
        host.Tailor(Sample.AdvertText);
        int calls = model.Requests.Count;

        host.Prove("run Kubernetes in production", "Ran Kubernetes for the billing API");
        host.Prove("Terraform is a plus", "Wrote Terrafrom");
        host.Press("Edit evidence: Terraform is a plus");
        host.TypeInto("Your evidence", Example);
        host.Settle();
        host.Press("Save");
        Assert.NotEmpty(host.FindAll("2 additions ready"));
        Assert.Equal(calls, model.Requests.Count);
        Assert.Equal([Example, "Ran Kubernetes for the billing API"],
            (await profiles.LoadAsync(Token)).Roles[0].Achievements.Skip(Sample.Acme.Achievements.Count).Select(a => a.Text).Order());

        host.Press("Re-tailor CV");
        host.WaitForCv();
        Assert.Equal((calls * 2) - 1, model.Requests.Count);
        Assert.Equal(1, model.CountOf(ScriptedModel.ReadJob));
        Assert.Contains(model.Requests, r => r.Input.Contains(Example) && r.Input.Contains("Ran Kubernetes for the billing API"));
    }

    [Fact]
    public async Task An_edited_profile_is_never_replaced_by_evidence_and_typed_words_are_protected()
    {
        ProfileStore profiles = new(_folder.Data);
        await profiles.SaveAsync(Sample.Profile with { Roles = [Sample.Acme] }, Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts);
        host.Press("Edit details");
        host.Click("Headline", Role.TextField);
        host.Type(" revised");
        host.Tailor("Terraform required");
        host.Prove("Terraform required", Example);
        Assert.NotEmpty(host.FindAll("Finish and save your profile edits first. Your words are still here."));
        Assert.DoesNotContain((await profiles.LoadAsync(Token)).Roles[0].Achievements, a => a.Text == Example);
        host.Press("Back");
        host.Press("Remove Terraform required");
        Assert.NotEmpty(host.FindAll("Remove this CV?"));
        host.Press("Cancel");
        host.Press("Open Terraform required");
        Assert.NotEmpty(host.FindAll("Your evidence"));
    }

    [Fact]
    public async Task A_failed_revision_keeps_the_previous_cv_and_the_evidence()
    {
        ProfileStore profiles = new(_folder.Data);
        await _folder.PrepareAsync(Token);
        ScriptedModel model = ScriptedModel.Working();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: new OneModel(model));
        host.Tailor(Sample.AdvertText);
        model.On(ScriptedModel.Match, new AiFailure(AiFailureReason.Busy, "Try later."), new ModelAnswer("""{"matches":[]}"""));
        host.Prove("Terraform is a plus", Example);
        host.Press("Re-tailor CV");
        host.WaitFor(() => host.FindAll("Try later.").Count > 0);
        host.Settle();
        Assert.NotEmpty(host.FindAll("Not shown yet"));
        Assert.NotEmpty(host.FindAll("1 addition ready"));
        host.Press("Re-tailor CV");
        host.WaitFor(() => host.FindAll("Partly shown").Count > 0);
        host.Settle();
        Assert.Single((await profiles.LoadAsync(Token)).Roles[0].Achievements, a => a.Text == Example);
        Assert.Empty(host.FindAll("Try later."));
        Assert.Empty(host.Check());
    }

    [Fact]
    public async Task Writing_choices_apply_to_the_first_run_and_can_change_for_the_next()
    {
        await _folder.PrepareAsync(Token);
        ScriptedModel model = ScriptedModel.Working();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: new OneModel(model));
        host.Tailor(Sample.AdvertText, "High", "Concise");
        Assert.NotEmpty(model.Requests);
        Assert.All(model.Requests, request => Assert.Equal(Effort.High, request.Effort));
        Assert.Contains(model.Requests, r => r.Instructions.Contains("one short sentence"));
        model.Requests.Clear();
        host.Press("run Kubernetes in production");
        host.Press("Put this first");
        host.Press("Tailoring options");
        host.Press("Low", Role.RadioButton);
        host.Press("Detailed", Role.RadioButton);
        Assert.Empty(host.Check());
        host.Key(Keys.Escape);
        host.Press("Re-tailor CV");
        host.WaitFor(() => model.CountOf(ScriptedModel.WriteRole) > 0 && host.FindAll("Save application").Count > 0);
        host.Settle();
        Assert.All(model.Requests, request => Assert.Equal(Effort.Low, request.Effort));
        Assert.Contains(model.Requests, r =>
            r.Instructions.Contains("six bullets") && r.Input.Contains("<priority_ids>"));
        Assert.Empty(host.Check());
    }
}
