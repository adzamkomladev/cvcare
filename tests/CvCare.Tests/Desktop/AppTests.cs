using CvCare.Application;
using CvCare.Application.Tailoring;
using CvCare.Desktop;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

/// <summary>Uses the window as a person would, without one being opened.</summary>
public sealed class AppTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly ScriptedModel _model = ScriptedModel.Working();

    public void Dispose() => _folder.Dispose();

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
        Assert.Empty(host.Check());

        host.Click("Save application", Role.Button);
        host.WaitFor(() => host.FindAll("Saved").Count > 0);
        Assert.Single(Directory.GetFiles(_folder.Data.ApplicationsFolder));
    }

    [Fact]
    public void A_role_without_its_basics_is_not_saved()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = Open(fonts);

        host.Click("Add a role", Role.Button);
        host.Settle();
        host.Click("Save", Role.Button);
        host.Settle();

        Assert.NotEmpty(host.FindAll("Enter the employer"));
        Assert.False(File.Exists(_folder.Data.ProfileFile));
    }

    private HeadlessHost Open(FontLibrary? fonts)
    {
        Workspace workspace =
            new(new ProfileStore(_folder.Data), new ApplicationStore(_folder.Data), TimeProvider.System);
        CvCareApp app = new(workspace, new CvTailor(_model), new FakeKeys("test-key"), _folder.Data.Path);
        HeadlessHost host = new(
            app, new HeadlessOptions { Width = 1100, Height = 1400, Fonts = fonts, Render = false });
        host.WaitFor(() => host.FindAll("About you").Count > 0);
        return host;
    }
}
