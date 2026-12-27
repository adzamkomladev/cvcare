namespace CvCare.Application.Ports;

public interface IAppUpdates
{
    Task<UpdateCheck> CheckAsync(CancellationToken cancellation);
}

public union UpdateCheck(AppUpdate, UpToDate, UpdateProblem);
public sealed record UpToDate;
public sealed record UpdateProblem(string Message, bool CanOpenManually = false);

public enum PackageKind { WindowsInstaller, MacDiskImage, DebianPackage, LinuxArchive }

/// <summary>The selected release owns its download. The UI never supplies a URL or command line.</summary>
public sealed record AppUpdate(Version Version, PackageKind Kind, long Bytes,
    Func<IProgress<int>, CancellationToken, Task<UpdateDownload>> DownloadAsync);

public union UpdateDownload(DownloadedUpdate, UpdateProblem);
public sealed record DownloadedUpdate(string Path, Func<CancellationToken, Task<UpdateProblem?>> OpenAsync);
