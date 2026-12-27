using CvCare.Application.Export;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class OpenApplicationTests : IDisposable
{
    private const string DraftNote = "This is the checked CV. Open Edit and export for your saved draft.";

    private readonly TemporaryFolder _folder = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Everything_about_an_application_is_one_tab_away_with_its_cv_in_sight()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = await OpenAsync(fonts, Saved());

        (string Tab, string Shows)[] parts =
        [
            ("Sources", $"Reworded from: {Sample.Migration.Text}"),
            ("Kept out", "Led everything"),
            ("Advert", Sample.AdvertText),
            ("Details", "Application notes"),
            ("Match", "Match with the job"),
        ];
        foreach ((string tab, string shows) in parts)
        {
            host.Press(tab, Role.Tab);
            Assert.NotEmpty(host.FindAll(shows));
            Assert.NotEmpty(host.FindAll("Print preview"));
            Assert.Empty(host.Check());
        }
    }

    [Fact]
    public async Task Typed_details_outlast_a_look_at_the_advert_and_are_saved()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = await OpenAsync(fonts, Saved());
        host.Press("Details", Role.Tab);
        host.Click("Application notes", Role.TextField);
        host.Type("Call on Monday");
        host.Settle();
        host.Press("Advert", Role.Tab);
        host.Press("Details", Role.Tab);
        host.Press("Save details");

        host.Press("Back");
        Assert.Empty(host.FindAll("Discard unsaved details?"));
        ApplicationStore store = new(_folder.Data);
        Assert.Equal("Call on Monday", Assert.Single((await store.ListAsync(Token)).Applications).Notes);
    }

    [Fact]
    public async Task A_cv_with_an_edited_draft_says_that_it_is_the_checked_one()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        JobApplication edited = Saved() with { Edition = Editions.Create(Sample.Cv, TemplateCatalog.Default(new())) };
        using HeadlessHost host = await OpenAsync(fonts, edited);
        Assert.NotEmpty(host.FindAll(DraftNote));
        Assert.Empty(host.Check());
    }

    [Fact]
    public async Task A_cv_without_a_draft_says_nothing_of_one()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = await OpenAsync(fonts, Saved());
        Assert.Empty(host.FindAll(DraftNote));
    }

    private static JobApplication Saved() =>
        JobApplication.Start(new JobPosting(Sample.AdvertText), Sample.Brief, Sample.Cv, DateTimeOffset.UnixEpoch);

    private async Task<HeadlessHost> OpenAsync(FontLibrary? fonts, JobApplication application)
    {
        await new ProfileStore(_folder.Data).SaveAsync(Sample.Profile, Token);
        await new ApplicationStore(_folder.Data).SaveAsync(application, Token);
        HeadlessHost host = _folder.Open(fonts);
        host.Press("Applications", Role.Tab);
        host.Press("Open the CV for Platform engineer");
        return host;
    }
}
