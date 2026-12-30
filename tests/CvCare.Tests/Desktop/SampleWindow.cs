using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Discovery;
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
        IProviders? providers = null, IAdvertReader? adverts = null, IAppUpdates? updates = null, int width = 1100,
        DocumentCipher? cipher = null, IWebResearch? research = null, float textScale = 1)
    {
        // Match Program's AddFonts callback so preview checks use the actual CV faces on every OS.
        if (fonts is not null)
        {
            Faces.Add(fonts);
        }

        DataFolder data = cipher is null ? folder.Data : new DataFolder(folder.Data.Path, cipher);
        Workspace workspace = new(new ProfileStore(data), new ApplicationStore(data),
            new PreferencesStore(data), TimeProvider.System);
        if (research is not null)
        {
            providers = new SettingsProviders { Research = research, SampleOnly = true };
        }

        CvCareApp app = new(workspace, new DesktopServices(providers ?? new Providers(Http, demo: true),
            paper ?? new Paper(), new ResumeReader(), adverts ?? new AdvertReader(), new PictureReader(), folder.Data.Path,
            Documents: cipher is null ? null : data.Documents, Updates: updates));
        HeadlessHost host = new(
            app, new HeadlessOptions { Width = width, Height = 1400, Fonts = fonts, Render = false, TextScale = textScale });
        host.WaitFor(() => host.FindAll("About you").Count > 0);
        return host;
    }
}
