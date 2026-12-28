using System.Net;
using System.Security.Cryptography;
using CvCare.Application.Ports;
using CvCare.Infrastructure.Updates;

namespace CvCare.Tests.Infrastructure;

public sealed class GitHubUpdateTests
{
    private const string Latest = "https://api.github.com/repos/adzamkomladev/cvcare/releases/latest";
    private const string Root = "https://github.com/adzamkomladev/cvcare/releases/download/v1.1.10/";
    private const string Storage = "https://release-assets.githubusercontent.com/download";
    private const string Win = "win-x64.msi";
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly byte[] Content = "package"u8.ToArray();

    [Fact]
    public async Task An_unsigned_package_does_not_have_a_trusted_publisher()
    {
        using Support.TemporaryFolder folder = new();
        string file = Path.Combine(folder.Data.Path, OperatingSystem.IsMacOS() ? "test.dmg" : "test.msi");
        await File.WriteAllBytesAsync(file, Content, Token);
        Assert.False(await UpdatePublisher.TrustedAsync(file, Token));
    }

    [Theory]
    [InlineData("win-x64", "C:/app/", "msi", PackageKind.WindowsInstaller)]
    [InlineData("osx-x64", "/Applications/", "dmg", PackageKind.MacDiskImage)]
    [InlineData("osx-arm64", "/Applications/", "dmg", PackageKind.MacDiskImage)]
    [InlineData("linux-arm64", "/usr/lib/cvcare/", "deb", PackageKind.DebianPackage)]
    [InlineData("linux-x64", "/usr/lib/cvcare", "deb", PackageKind.DebianPackage)]
    [InlineData("linux-x64", "/home/me/cvcare/", "tar.gz", PackageKind.LinuxArchive)]
    [InlineData("linux-arm64", "/opt/cvcare/", "tar.gz", PackageKind.LinuxArchive)]
    public async Task Picks_only_the_matching_package_and_rechecks_it_before_opening(
        string rid, string directory, string extension, PackageKind kind)
    {
        string suffix = $"{rid}.{extension}";
        string json = Release($"{Asset("wrong.msi")},{Asset(suffix + ".sha256")},{Asset(suffix)}");
        Server server = new(json);
        using HttpClient http = new(server);
        GitHubUpdates source = new(http, "1.1.2", rid, directory);
        if (await source.CheckAsync(Token) is not AppUpdate update)
        {
            Assert.Fail("Expected a newer release.");
            return;
        }

        Assert.Equal(new Version(1, 1, 10), update.Version);
        Assert.Equal(kind, update.Kind);
        Assert.Equal([Latest], server.Requests);
        if (await update.DownloadAsync(new Progress<int>(), Token) is not DownloadedUpdate file)
        {
            Assert.Fail("Expected a verified download.");
            return;
        }

        FileInfo package = new(file.Path);
        try
        {
            Assert.Equal([Latest, Root + "CvCare-1.1.10-" + suffix, Storage], server.Requests);
            Assert.Equal("CvCare-1.1.10-" + suffix, package.Name);
            Assert.Equal(Content, await File.ReadAllBytesAsync(file.Path, Token));
            if (OperatingSystem.IsWindows())
            {
                Assert.Contains("ZoneId=3", await File.ReadAllTextAsync(file.Path + ":Zone.Identifier", Token));
            }

            await File.WriteAllBytesAsync(file.Path, "changed"u8.ToArray(), Token);
            Assert.NotNull(await file.OpenAsync(Token));
        }
        finally
        {
            package.Delete();
            package.Directory!.Delete();
        }
    }

    [Theory]
    [InlineData("1.1.10")]
    [InlineData("1.1.11")]
    [InlineData("1.2.0")]
    public async Task Current_and_newer_installations_do_not_offer_a_downgrade(string installed)
    {
        using HttpClient http = new(new Server(Release(Asset(Win))));
        Assert.True(await new GitHubUpdates(http, installed, "win-x64", "").CheckAsync(Token) is UpToDate);
    }

    [Fact]
    public async Task Unpublished_malformed_or_ambiguous_packages_fail_closed()
    {
        string json = Release(Asset(Win));
        string[] rejected =
        [
            "{", "null", "{}", Release("null"), Release(Asset("osx-x64.dmg")),
            Release($"{Asset(Win)},{Asset(Win)}"),
            json.Replace("v1.1.10", "v1.1.10-rc1", StringComparison.Ordinal),
            json.Replace("draft\":false", "draft\":true", StringComparison.Ordinal),
            json.Replace("prerelease\":false", "prerelease\":true", StringComparison.Ordinal),
            json.Replace(Root, "https://example.org/", StringComparison.Ordinal),
            json.Replace("sha256:", "sha512:", StringComparison.Ordinal),
            json.Replace("uploaded", "starter", StringComparison.Ordinal),
            json.Replace("size\":7", "size\":134217729", StringComparison.Ordinal),
        ];
        foreach (string value in rejected)
        {
            using HttpClient http = new(new Server(value));
            Assert.True(await new GitHubUpdates(http, "1.1.2", "win-x64", "").CheckAsync(Token) is UpdateProblem);
        }
    }

    [Theory]
    [InlineData("http://release-assets.githubusercontent.com/download", "package")]
    [InlineData("https://example.org/file", "package")]
    [InlineData(Storage, "changed")]
    [InlineData(Storage, "short")]
    [InlineData(Storage, "excess data")]
    public async Task Wrong_host_length_or_hash_never_reaches_the_installer(string redirect, string content)
    {
        Server server = new(Release(Asset(Win)), redirect, System.Text.Encoding.UTF8.GetBytes(content));
        using HttpClient http = new(server);
        if (await new GitHubUpdates(http, "1.1.2", "win-x64", "").CheckAsync(Token) is AppUpdate update)
        {
            Assert.True(await update.DownloadAsync(new Progress<int>(), Token) is UpdateProblem);
            Assert.Equal(redirect == Storage ? 3 : 2, server.Requests.Count);
            return;
        }

        Assert.Fail("Expected an update.");
    }

    private static string Release(string assets) => $$"""
        {"tag_name":"v1.1.10","draft":false,"prerelease":false,"assets":[{{assets}}]}
        """;

    private static string Asset(string suffix)
    {
        string name = "CvCare-1.1.10-" + suffix;
        return $$"""
            {"name":"{{name}}","state":"uploaded","size":7,"digest":"sha256:{{Convert.ToHexString(SHA256.HashData(Content))}}",
            "browser_download_url":"{{Root}}{{name}}"}
            """;
    }

    private sealed class Server(string release, string redirect = Storage, byte[]? bytes = null) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Null(request.Headers.Authorization);
            Assert.Null(request.Content);
            Assert.Equal(HttpMethod.Get, request.Method);
            Requests.Add(request.RequestUri!.AbsoluteUri);
            return Task.FromResult(Requests.Count switch
            {
                1 => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(release) },
                2 => new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri(redirect) } },
                _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes ?? Content) },
            });
        }
    }
}
