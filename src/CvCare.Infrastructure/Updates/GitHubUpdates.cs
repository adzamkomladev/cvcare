using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Updates;

/// <summary>Only stable releases and the exact package for this installation are eligible.</summary>
public sealed class GitHubUpdates : IAppUpdates
{
    private const string Latest = "https://api.github.com/repos/adzamkomladev/cvcare/releases/latest";
    private const string Releases = "https://github.com/adzamkomladev/cvcare/releases/download";
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        ConnectTimeout = TimeSpan.FromSeconds(12),
    })
    {
        Timeout = Timeout.InfiniteTimeSpan,
        MaxResponseContentBufferSize = 512_000,
    };

    private readonly HttpClient _http;
    private readonly string _installed;
    private readonly string _rid;
    private readonly bool _debian;

    public GitHubUpdates(string installed)
        : this(Client, installed, RuntimeInformation.RuntimeIdentifier, AppContext.BaseDirectory) { }

    internal GitHubUpdates(HttpClient http, string installed, string rid, string directory)
    {
        _http = http;
        _installed = installed;
        _rid = rid;
        _debian = directory.TrimEnd('/') == "/usr/lib/cvcare";
    }

    public async Task<UpdateCheck> CheckAsync(CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (Parse(_installed) is not { } current)
        {
            return new UpdateProblem("This build has no release version to compare.");
        }

        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, Latest);
            request.Headers.UserAgent.ParseAdd("CvCare");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using HttpResponseMessage response = await _http.SendAsync(request, deadline.Token).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            {
                return new UpdateProblem("GitHub limited update checks. Try again later.");
            }

            if (response.StatusCode != HttpStatusCode.OK)
            {
                return Unavailable();
            }

            byte[] data = await response.Content.ReadAsByteArrayAsync(deadline.Token).ConfigureAwait(false);
            Release? release = JsonSerializer.Deserialize(data, ReleaseJson.Default.Release);
            if (release is not { Draft: false, Prerelease: false, TagName: ['v', .. var number] }
                || Parse(number) is not { } version)
            {
                return Unavailable();
            }

            return version <= current ? new UpToDate() : Select(release, version);
        }
        catch (Exception error) when (error is JsonException or HttpRequestException or IOException
            || error is OperationCanceledException && !cancellation.IsCancellationRequested)
        {
            return Unavailable();
        }
    }

    private UpdateCheck Select(Release release, Version version)
    {
        (PackageKind kind, string extension) = _rid switch
        {
            "win-x64" => (PackageKind.WindowsInstaller, "msi"),
            "osx-arm64" or "osx-x64" => (PackageKind.MacDiskImage, "dmg"),
            "linux-arm64" or "linux-x64" when _debian => (PackageKind.DebianPackage, "deb"),
            "linux-arm64" or "linux-x64" => (PackageKind.LinuxArchive, "tar.gz"),
            _ => (default, ""),
        };
        string name = $"CvCare-{version}-{_rid}.{extension}";
        string url = $"{Releases}/v{version}/{name}";
        if (extension.Length == 0 || release.Assets.Where(a => a?.Name == name).ToArray() is not
            [{ State: "uploaded", Size: > 0 and <= 134_217_728, Digest: { Length: 71 } digest } asset]
            || asset.BrowserDownloadUrl != url || !digest.StartsWith("sha256:", StringComparison.Ordinal)
            || !digest[7..].All(char.IsAsciiHexDigit))
        {
            return new UpdateProblem("No verified package is available for this installation. Try again later.");
        }

        UpdatePackage package = new(_http, new Uri(url), name, asset.Size, digest[7..]);
        return new AppUpdate(version, kind, asset.Size, package.DownloadAsync);
    }

    private static Version? Parse(string value) =>
        Version.TryParse(value, out Version? version) && version is { Build: >= 0, Revision: -1 }
            && version.ToString() == value ? version : null;

    private static UpdateProblem Unavailable() => new("Couldn't check GitHub for updates. Try again later.");
}

internal sealed record Release(string TagName, bool Draft, bool Prerelease, Asset?[] Assets);
internal sealed record Asset(string Name, string State, long Size, string? Digest, string BrowserDownloadUrl);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true,
    AllowDuplicateProperties = false)]
[JsonSerializable(typeof(Release))]
internal sealed partial class ReleaseJson : JsonSerializerContext;
