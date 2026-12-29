using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Updates;

/// <summary>Only a complete, verified package gets its installable name. Opening it is a second user action.</summary>
internal sealed class UpdatePackage(HttpClient http, Uri url, string name, long size, string sha256)
{
    public async Task<UpdateDownload> DownloadAsync(IProgress<int> progress, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromMinutes(30));
        DirectoryInfo? staging = null;
        try
        {
            using HttpResponseMessage response = await PackageAsync(deadline.Token).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK ||
                response.Content.Headers.ContentLength is long length && length != size)
            {
                return Failed();
            }

            staging = Directory.CreateTempSubdirectory("CvCare-");
            string draft = Path.Combine(staging.FullName, "download.part");
            string path = Path.Combine(staging.FullName, name);
            await using Stream input = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
            if (!await SaveAsync(input, draft, progress, deadline.Token).ConfigureAwait(false))
            {
                return IntegrityFailure();
            }

            if (OperatingSystem.IsWindows())
            {
                await File.WriteAllTextAsync(draft + ":Zone.Identifier", $"[ZoneTransfer]\r\nZoneId=3\r\nHostUrl={url}\r\n",
                    deadline.Token).ConfigureAwait(false);
            }

            deadline.Token.ThrowIfCancellationRequested();
            File.Move(draft, path);
            if (UpdatePublisher.Required && !await UpdatePublisher.TrustedAsync(path, deadline.Token).ConfigureAwait(false))
            {
                return IntegrityFailure();
            }

            staging = null;
            return new DownloadedUpdate(path, token => OpenAsync(path, token));
        }
        catch (Exception error) when (error is HttpRequestException or IOException or UnauthorizedAccessException
            || error is OperationCanceledException && !cancellation.IsCancellationRequested)
        {
            return Failed();
        }
        finally
        {
            if (staging is not null)
            {
                try
                {
                    File.Delete(Path.Combine(staging.FullName, "download.part"));
                    File.Delete(Path.Combine(staging.FullName, name));
                    staging.Delete();
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    // A locked partial file is never offered to the installer.
                }
            }
        }
    }

    private async Task<HttpResponseMessage> PackageAsync(CancellationToken cancellation)
    {
        HttpResponseMessage response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellation)
            .ConfigureAwait(false);
        // GitHub redirects a release link to a temporary URL on its asset host. Never follow arbitrary redirects.
        if (response.StatusCode is HttpStatusCode.Found or HttpStatusCode.TemporaryRedirect
            && response.Headers.Location is
            {
                IsAbsoluteUri: true, Scheme: "https", IsDefaultPort: true,
                UserInfo: "", Host: "release-assets.githubusercontent.com"
            } location)
        {
            response.Dispose();
            return await http.GetAsync(location, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        }

        return response;
    }

    private async Task<bool> SaveAsync(Stream input, string path, IProgress<int> progress, CancellationToken cancellation)
    {
        await using FileStream file = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, true);
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[64 * 1024];
        long total = 0;
        int last = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, cancellation).ConfigureAwait(false)) > 0)
        {
            total += read;
            if (total > size)
            {
                return false;
            }

            hash.AppendData(buffer, 0, read);
            await file.WriteAsync(buffer.AsMemory(0, read), cancellation).ConfigureAwait(false);
            int percent = (int)(total * 100 / size);
            if (percent != last)
            {
                progress.Report(percent);
                last = percent;
            }
        }

        return total == size && Convert.ToHexString(hash.GetHashAndReset()).Equals(sha256, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<UpdateProblem?> OpenAsync(string path, CancellationToken cancellation)
    {
        try
        {
            await using FileStream file = File.OpenRead(path);
            if (file.Length != size || !Convert.ToHexString(await SHA256.HashDataAsync(file, cancellation).ConfigureAwait(false))
                    .Equals(sha256, StringComparison.OrdinalIgnoreCase))
            {
                return IntegrityFailure();
            }

            if (UpdatePublisher.Required && !await UpdatePublisher.TrustedAsync(path, cancellation).ConfigureAwait(false))
            {
                return IntegrityFailure();
            }

            return OpenVerified(path, cancellation);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new UpdateProblem("Couldn't read the file. Download the update again.");
        }
    }

    private static UpdateProblem? OpenVerified(string path, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        try
        {
            using Process? installer = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return null;
        }
        catch (Exception error) when (error is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return new UpdateProblem("Couldn't open the file. Copy its path to open it manually.", CanOpenManually: true);
        }
    }

    private static UpdateProblem Failed() => new("Couldn't download the update. Check your connection and available space.");
    private static UpdateProblem IntegrityFailure() => new("This file failed verification. Download the update again.");
}
