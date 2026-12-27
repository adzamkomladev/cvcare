using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Desktop;
using CvCare.Desktop.Look;
using CvCare.Infrastructure.Chat;
using CvCare.Infrastructure.Import;
using CvCare.Infrastructure.Paper;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

internal static class SampleWindow
{
    private static readonly HttpClient Http = new();

    public static HeadlessHost Open(this TemporaryFolder folder, FontLibrary? fonts, IPaper? paper = null,
        IProviders? providers = null, IAdvertReader? adverts = null, IAppUpdates? updates = null)
    {
        // Match Program's AddFonts callback so preview checks use the actual CV faces on every OS.
        if (fonts is not null)
        {
            Faces.Add(fonts);
        }

        Workspace workspace = new(new ProfileStore(folder.Data), new ApplicationStore(folder.Data),
            new PreferencesStore(folder.Data), TimeProvider.System);
        CvCareApp app = new(workspace, new DesktopServices(providers ?? new Providers(Http, demo: true),
            paper ?? new Paper(), new ResumeReader(), adverts ?? new AdvertReader(), new PictureReader(), folder.Data.Path,
            Updates: updates));
        HeadlessHost host = new(
            app, new HeadlessOptions { Width = 1100, Height = 1400, Fonts = fonts, Render = false });
        host.WaitFor(() => host.FindAll("About you").Count > 0);
        return host;
    }
}
