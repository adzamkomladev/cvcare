using CvCare.Domain.Profiles;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;
using Role = CushtyUI.Role;

namespace CvCare.Tests.Desktop;

/// <summary>What a model reads or drafts goes in front of the user first.</summary>
public sealed class PictureAndDraftTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task A_screenshot_fills_the_advert_and_nothing_is_tailored_yet()
    {
        await _folder.PrepareAsync(Token);
        string path = Path.Combine(_folder.Data.Path, "advert.png");
        await File.WriteAllBytesAsync(path, SamplePicture.Header(), Token);
        ScriptedModel model = ScriptedModel.Working();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: new OneModel(model));
        host.Press("Tailor a CV", Role.Tab);

        host.DropFiles(600, 400, [path]);
        host.WaitFor(() => host.FindAll("Send screenshots").Count > 0);
        Assert.Empty(model.Requests);
        host.Press("Send screenshots");
        host.WaitFor(() => host.Find("Job advert", Role.TextField).Value?.Length > 0);

        Assert.StartsWith("Platform engineer", host.Find("Job advert", Role.TextField).Value, StringComparison.Ordinal);
        Assert.Equal(1, model.CountOf(ScriptedModel.ReadPictures));
        Assert.Single(model.Requests);
        host.Settle();
        Assert.Empty(host.Check());
    }

    [Fact]
    public async Task A_late_screenshot_asks_before_it_fills_an_advert_that_was_cleared_meanwhile()
    {
        await _folder.PrepareAsync(Token);
        string path = Path.Combine(_folder.Data.Path, "advert.png");
        await File.WriteAllBytesAsync(path, SamplePicture.Header(), Token);
        SlowModel model = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: new OneModel(model));
        host.Press("Tailor a CV", Role.Tab);
        host.Click("Job advert", Role.TextField);
        host.Type("Mine");
        host.DropFiles(600, 400, [path]);
        host.WaitFor(() => host.FindAll("Send screenshots").Count > 0);
        host.Click("Send screenshots", Role.Button);
        host.Click("Job advert", Role.TextField);
        host.Key(Keys.A, KeyModifiers.Ctrl);
        host.Key(Keys.Delete);
        host.Settle(2, work: false);
        model.Go.SetResult();
        host.WaitFor(() => host.FindAll("Replace this job description?").Count > 0);

        Assert.Equal("", host.Find("Job advert", Role.TextField).Value ?? "");
    }

    [Fact]
    public async Task A_copied_screenshot_can_be_pasted_into_the_advert()
    {
        await _folder.PrepareAsync(Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: new OneModel(ScriptedModel.Working()));
        host.Press("Tailor a CV", Role.Tab);
        host.TextInput.ClipboardImage = SamplePicture.Header();

        host.Click("Job advert", Role.TextField);
        host.ContextClick("Job advert", Role.TextField);
        host.Settle();
        host.Click("Paste", Role.MenuItem);
        host.WaitFor(() => host.FindAll("Send screenshots").Count > 0);
        host.Press("Send screenshots");

        host.WaitFor(() => host.Find("Job advert", Role.TextField).Value?.Length > 0);
    }

    [Fact]
    public async Task A_description_becomes_a_draft_that_only_saving_keeps()
    {
        await _folder.PrepareAsync(Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: new OneModel(ScriptedModel.Working()));
        host.Press("Write with AI");
        host.Click("About your work", Role.TextField);
        host.Type("I'm Ada Example, a backend engineer. I've worked at Globex since March 2021. I moved 12 services to Kubernetes.");
        host.Settle();
        host.Click("Draft my profile", Role.Button);
        host.WaitFor(() => host.FindAll("View source").Count > 0);
        host.Settle();

        Assert.Empty(host.Check());
        Assert.NotEqual("Globex", (await LoadAsync()).Roles[0].Employer);
        host.Click("Save", Role.Button);
        host.WaitFor(() => host.FindAll("View source").Count == 0);
        var saved = await LoadAsync();
        Assert.Equal("Moved 12 services to Kubernetes", Assert.Single(Assert.Single(saved.Roles).Achievements).Text);
        Assert.Equal(Sample.Profile.Contact, saved.Contact);
    }

    [Fact]
    public async Task A_description_that_was_typed_is_not_lost_by_closing()
    {
        await _folder.PrepareAsync(Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: new OneModel(ScriptedModel.Working()));
        host.Press("Write with AI");
        host.Click("About your work", Role.TextField);
        host.Type("I'm Ada Example");
        host.RequestClose();
        host.Settle();

        Assert.False(host.QuitRequested);
        Assert.NotEmpty(host.FindAll("Discard and close"));
    }

    private Task<CareerProfile> LoadAsync() => new ProfileStore(_folder.Data).LoadAsync(Token);
}
