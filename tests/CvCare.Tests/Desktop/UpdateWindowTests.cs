using CvCare.Application.Ports;
using CvCare.Desktop.Updates;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class UpdateWindowTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly Releases _source = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData(PackageKind.WindowsInstaller, "Open installer")]
    [InlineData(PackageKind.MacDiskImage, "Open disk image")]
    [InlineData(PackageKind.DebianPackage, "Open package")]
    [InlineData(PackageKind.LinuxArchive, "Open archive")]
    public void An_update_needs_separate_consent_to_download_and_open(PackageKind kind, string action)
    {
        _source.Kind = kind;
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, updates: _source);
        host.Settle();
        Assert.Equal(1, _source.Checks);
        Assert.Empty(host.FindAll("Download update"));
        Assert.Empty(host.Check());
        Click(host, "View update");
        Assert.Equal(0, _source.Downloads);
        Assert.Empty(host.Check());
        Click(host, "Download update");
        Assert.Equal(1, _source.Downloads);
        Assert.Equal(0, _source.Opens);
        Assert.Empty(host.Check());
        Click(host, action);
        Assert.Equal(1, _source.Opens);
        Assert.Empty(host.FindAll("View update"));
    }

    [Fact]
    public void Dismissing_one_version_does_not_hide_the_next_hourly_release()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, updates: _source);
        host.Settle();
        host.Resize(440, 760);
        host.Settle();
        Click(host, "View update");
        Assert.Empty(host.Check());
        Click(host, "Later");
        host.Advance(3601, 3601);
        Assert.Equal(2, _source.Checks);
        Assert.Empty(host.FindAll("View update"));
        _source.Version = new Version(2, 0, 1);
        host.Advance(3601, 3601);
        host.Settle();
        Assert.Equal(3, _source.Checks);
        Assert.NotEmpty(host.FindAll("CV Care v2.0.1 is available"));
        Assert.Empty(host.Check());
    }

    [Fact]
    public async Task A_cancelled_download_can_be_retried_and_cannot_overlap_a_second_request()
    {
        using UpdateCenter center = new(_source);
        await center.CheckAsync(0, manual: true);
        _source.PauseDownload = true;
        Task first = center.ProceedAsync();
        Assert.True(center.Busy);
        await center.CheckAsync(3600, manual: false);
        await center.ProceedAsync();
        Assert.Equal(1, _source.Checks);
        Assert.Equal(1, _source.Downloads);
        center.Cancel();
        await first;
        Assert.False(center.Busy);
        Assert.Null(center.Ready);
        Assert.Null(center.Error);
        _source.PauseDownload = false;
        await center.ProceedAsync();
        Assert.NotNull(center.Ready);
        Assert.Equal(2, _source.Downloads);
        Assert.Equal(0, _source.Opens);
    }

    [Fact]
    public void A_missing_file_handler_leaves_the_verified_path_available()
    {
        _source.OpenProblem = new UpdateProblem("No installer", CanOpenManually: true);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, updates: _source);
        host.Settle();
        Click(host, "View update");
        Click(host, "Download update");
        Click(host, "Open installer");
        Assert.NotEmpty(host.FindAll("Copy file path"));
        Assert.NotEmpty(host.FindAll("No installer"));
        Assert.Empty(host.Check());
    }

    [Fact]
    public async Task Switching_off_stops_hourly_and_startup_requests_but_allows_manual_checks()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using (HeadlessHost host = _folder.Open(fonts, updates: _source))
        {
            Click(host, "Settings", Role.Tab);
            Click(host, "Check automatically", Role.Switch);
            host.Advance(3601, 3601);
            Assert.Equal(1, _source.Checks);
            Assert.Empty(host.FindAll("View update"));
        }

        PreferencesStore store = new(_folder.Data);
        Assert.False((await store.LoadAsync(TestContext.Current.CancellationToken)).CheckForUpdates);
        using HeadlessHost next = _folder.Open(fonts, updates: _source);
        Click(next, "Settings", Role.Tab);
        Assert.Equal(1, _source.Checks);
        _source.Offline = true;
        Click(next, "Check for updates");
        Assert.NotEmpty(next.FindAll("Offline"));
        _source.Offline = false;
        Click(next, "Check for updates");
        Assert.Equal(3, _source.Checks);
        Assert.NotEmpty(next.FindAll("Download update"));
        Assert.Empty(next.Check());
    }

    private static void Click(HeadlessHost host, string name, Role role = Role.Button)
    {
        host.Click(name, role);
        host.Settle();
    }

    private sealed class Releases : IAppUpdates
    {
        public int Checks { get; private set; }
        public int Downloads { get; private set; }
        public int Opens { get; private set; }
        public bool Offline { get; set; }
        public bool PauseDownload { get; set; }
        public UpdateProblem? OpenProblem { get; set; }
        public Version Version { get; set; } = new(2, 0, 0);
        public PackageKind Kind { get; set; }

        public Task<UpdateCheck> CheckAsync(CancellationToken cancellation)
        {
            Checks++;
            return Task.FromResult<UpdateCheck>(Offline
                ? new UpdateProblem("Offline")
                : new AppUpdate(Version, Kind, 12_500_000, Download));
        }

        private async Task<UpdateDownload> Download(IProgress<int> progress, CancellationToken cancellation)
        {
            Downloads++;
            if (PauseDownload)
            {
                await Task.Delay(Timeout.Infinite, cancellation);
            }

            progress.Report(100);
            return new DownloadedUpdate("sample", Open);
        }

        private Task<UpdateProblem?> Open(CancellationToken cancellation)
        {
            Opens++;
            return Task.FromResult(OpenProblem);
        }
    }
}
