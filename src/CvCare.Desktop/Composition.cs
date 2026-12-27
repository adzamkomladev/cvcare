using CvCare.Application;
using CvCare.Application.Tailoring;
using CvCare.Infrastructure.Anthropic;
using CvCare.Infrastructure.Security;
using CvCare.Infrastructure.Storage;

namespace CvCare.Desktop;

/// <summary>Puts the app together: the one place that knows which adapter stands behind each port.</summary>
internal static class Composition
{
    public static CvCareApp CreateApp()
    {
        DataFolder folder = DataFolder.Resolve();
        ApiKeyStore keys = new();
        // One client for the life of the app. Replies are streamed and timed by the adapter, not by the client.
        HttpClient http = new() { Timeout = Timeout.InfiniteTimeSpan };
        AnthropicModel model = new(http, keys, AnthropicOptions.FromEnvironment(), TimeProvider.System);
        Workspace workspace = new(new ProfileStore(folder), new ApplicationStore(folder), TimeProvider.System);
        return new CvCareApp(workspace, new CvTailor(model), keys, folder.Path);
    }
}
