using CvCare.Application;
using CvCare.Application.Ports;
using CvCare.Desktop.Look;
using CvCare.Infrastructure.Chat;
using CvCare.Infrastructure.Import;
using CvCare.Infrastructure.Paper;
using CvCare.Infrastructure.Security;
using CvCare.Infrastructure.Storage;
using CvCare.Infrastructure.Updates;

namespace CvCare.Desktop;

/// <summary>Puts the app together: the one place that knows which adapter stands behind each port.</summary>
internal static class Composition
{
    public static CvCareApp CreateApp()
    {
        DataFolder folder = DataFolder.Resolve();
        bool demo = Environment.GetEnvironmentVariable("CVCARE_DRIVE") == "1"
            && Environment.GetEnvironmentVariable(DataFolder.Variable) is { Length: > 0 };
        if (!demo)
        {
            folder = new DataFolder(folder.Path, new DocumentCipher(new ApiKeyStore(null, "CvCare/DocumentKey")));
        }

        HttpClient http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            Timeout = Timeout.InfiniteTimeSpan,
            MaxResponseContentBufferSize = 2_000_000,
        };
        Workspace workspace = new(
            new ProfileStore(folder), new ApplicationStore(folder), new PreferencesStore(folder), TimeProvider.System);
        Providers providers = new(http, demo);
        return new CvCareApp(workspace, new DesktopServices(providers, new Paper(), new ResumeReader(),
            demo ? new SampleAdverts() : new AdvertReader(), new PictureReader(), folder.Path, demo ? null : folder.Documents,
            demo ? null : new GitHubUpdates(BuildInfo.Version)));
    }

    private sealed class SampleAdverts : IAdvertReader
    {
        private readonly AdvertReader _reader = new();
        private int _reads;

        public Task<ReadResult> FetchAsync(string address, CancellationToken cancellation) => address switch
        {
            "https://jobs.example.org/1" => Task.FromResult<ReadResult>(new SourceText(
                ++_reads > 1 ? "Platform engineer at Globex\nRun Kubernetes in production. Terraform required. Hybrid in Leeds. Closes 2030-05-03.\nPermanent. GBP 65000–85000/year."
                : "Platform engineer at Globex\nRun Kubernetes in production. Terraform is a plus. Hybrid in Leeds. Closes 2030-05-10.\nPermanent. GBP 65000–85000/year.")),
            "https://jobs.example.org/2" => Task.FromResult<ReadResult>(new SourceText(
                "Backend developer at Northwind\nBuild billing services in C# and maintain a public API. Terraform required.\nRemote worldwide. Contract. USD 75000–90000/year.")),
            _ => _reader.FetchAsync(address, cancellation),
        };
    }
}
