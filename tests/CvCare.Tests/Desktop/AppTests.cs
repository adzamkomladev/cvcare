using CvCare.Application;
using CvCare.Application.Ports;
using CvCare.Desktop;
using CvCare.Infrastructure.Chat;
using CvCare.Infrastructure.Import;
using CvCare.Infrastructure.Paper;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

/// <summary>Uses the window as a person would, without one being opened.</summary>
public sealed class AppTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private static readonly HttpClient Http = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task An_edited_draft_has_a_live_preview_and_closing_requires_confirmation()
    {
        await new ProfileStore(_folder.Data).SaveAsync(Sample.Profile, TestContext.Current.CancellationToken);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = Open(fonts);
        host.Click("General CV", Role.Tab);
        host.Settle();
        Assert.NotEmpty(host.FindAll("Print preview"));
        host.Click("Headline", Role.TextField);
        host.Type(" revised");
        host.Settle();
        Assert.Empty(host.Check());
        host.RequestClose();
        host.Settle();
        Assert.False(host.QuitRequested);
        Assert.NotEmpty(host.FindAll("Discard and close"));
    }

    [Fact]
    public void Prefill_needs_explicit_confirmation_before_disk_changes()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = Open(fonts);
        host.Click("Import CV", Role.Button);
        host.Settle();
        host.Click("Source text", Role.TextField);
        host.Type("Ada Example");
        host.Settle();
        host.Click("Prefill for review", Role.Button);
        host.Settle();
        Assert.False(File.Exists(_folder.Data.ProfileFile));
        host.Click("Save", Role.Button);
        host.WaitFor(() => File.Exists(_folder.Data.ProfileFile));
    }

    [Fact]
    public async Task A_cv_is_tailored_and_its_application_kept()
    {
        await new ProfileStore(_folder.Data).SaveAsync(Sample.Profile, TestContext.Current.CancellationToken);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = Open(fonts);

        host.Click("Tailor a CV", Role.Tab);
        host.Settle();
        host.Click("Job advert", Role.TextField);
        host.Type(Sample.AdvertText);
        host.Settle();
        host.Click("Tailor my CV", Role.Button);
        host.WaitFor(() => host.FindAll("Save application").Count > 0);
        host.Settle();
        Assert.Empty(host.Check());

        host.Click("Save application", Role.Button);
        host.WaitFor(() => host.FindAll("Edit and export").Count > 0);
        Assert.Single(Directory.GetFiles(_folder.Data.ApplicationsFolder));
    }

    [Fact]
    public void A_role_without_its_basics_is_not_saved()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = Open(fonts);

        host.Click("Full name", Role.TextField);
        host.Type("Ada Example");
        host.Click("Experience", Role.Tab);
        host.Settle();
        host.Click("Add a role", Role.Button);
        host.Settle();
        host.Click("About you", Role.Tab);
        host.Settle();
        host.Click("Save", Role.Button);
        host.Settle();

        // The page opens the part that needs mending.
        Assert.NotEmpty(host.FindAll("Enter the employer"));
        Assert.False(File.Exists(_folder.Data.ProfileFile));
    }

    [Fact]
    public async Task Leaving_an_application_with_unsaved_details_asks_first()
    {
        await new ProfileStore(_folder.Data).SaveAsync(Sample.Profile, TestContext.Current.CancellationToken);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = Open(fonts);
        host.Click("Tailor a CV", Role.Tab);
        host.Settle();
        host.Click("Job advert", Role.TextField);
        host.Type(Sample.AdvertText);
        host.Settle();
        host.Click("Tailor my CV", Role.Button);
        host.WaitFor(() => host.FindAll("Save application").Count > 0);
        host.Click("Save application", Role.Button);
        host.WaitFor(() => host.FindAll("Edit and export").Count > 0);
        host.Click("Applications", Role.Tab);
        host.Settle();
        host.Click("Open the CV for Globex seeks a platform engineer", Role.Button);
        host.Settle();
        host.Click("Details", Role.Tab);
        host.Settle();
        host.Click("Application notes", Role.TextField);
        host.Type("Call on Monday");
        host.Settle();
        Assert.Empty(host.Check());

        host.Click("Back", Role.Button);
        host.Settle();
        Assert.NotEmpty(host.FindAll("Discard unsaved details?"));
        host.Click("Discard", Role.Button);
        host.Settle();
        Assert.NotEmpty(host.FindAll("New application"));
    }

    [Fact]
    public async Task Search_goes_to_a_section_and_the_theme_chosen_there_is_kept()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = Open(fonts);
        host.Click("Search", Role.Button);
        host.Settle();
        host.Type("dark");
        host.Settle();
        host.Key(Keys.Enter);
        host.WaitFor(() => File.Exists(Path.Combine(_folder.Data.Path, "preferences.json")));
        host.Settle();
        host.Click("Search", Role.Button);
        host.Settle();
        host.Type("settings");
        host.Settle();
        host.Key(Keys.Enter);
        host.Settle();
        Assert.NotEmpty(host.FindAll("Your data"));
        Preferences kept = await new PreferencesStore(_folder.Data).LoadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(Appearance.Dark, kept.Appearance);
        Assert.Empty(host.Check());
    }

    [Fact]
    public async Task What_a_profile_lacks_is_gone_to_and_the_mistake_in_a_folded_entry_is_opened()
    {
        CvCare.Domain.Profiles.Role silent = Sample.Acme with { Achievements = [] };
        await new ProfileStore(_folder.Data).SaveAsync(
            Sample.Profile with { Roles = [silent] }, TestContext.Current.CancellationToken);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = Open(fonts);
        host.Click("Go to it", Role.Button);
        host.Settle();
        host.Click("What you did", Role.TextField);
        host.Type("Built a billing API");
        host.Click("Employer", Role.TextField);
        host.Key(Keys.A, KeyModifiers.Ctrl);
        host.Key(Keys.Delete);
        host.Click(silent.Title, Role.Button);
        host.Settle();
        Assert.Empty(host.FindAll("Enter the employer"));

        host.Click("Save", Role.Button);
        host.Settle();

        Assert.NotEmpty(host.FindAll("Enter the employer"));
        Assert.Empty(host.Check());
    }

    private HeadlessHost Open(FontLibrary? fonts)
    {
        Workspace workspace = new(new ProfileStore(_folder.Data), new ApplicationStore(_folder.Data),
            new PreferencesStore(_folder.Data), TimeProvider.System);
        CvCareApp app = new(workspace, new DesktopServices(new Providers(Http), new Paper(), new ResumeReader(),
            new AdvertReader(), _folder.Data.Path));
        HeadlessHost host = new(
            app, new HeadlessOptions { Width = 1100, Height = 1400, Fonts = fonts, Render = false });
        host.WaitFor(() => host.FindAll("About you").Count > 0);
        return host;
    }
}
