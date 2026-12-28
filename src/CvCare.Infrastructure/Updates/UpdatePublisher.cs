using System.ComponentModel;
using System.Diagnostics;

namespace CvCare.Infrastructure.Updates;

internal static class UpdatePublisher
{
#if CVCARE_SIGNED
    internal static bool Required => true;
#else
    internal static bool Required => false;
#endif

    internal static async Task<bool> TrustedAsync(string path, CancellationToken cancellation)
    {
        if (Environment.ProcessPath is not { } installed)
        {
            return false;
        }

        try
        {
            if (OperatingSystem.IsWindows())
            {
                return await Task.Run(() => OperatingSystem.IsWindows() && WindowsPublisher.Fingerprint(path) is { } signer
                    && signer == WindowsPublisher.Fingerprint(installed), cancellation).ConfigureAwait(false);
            }

            if (OperatingSystem.IsMacOS())
            {
                string? team = await MacTeamAsync(installed, cancellation).ConfigureAwait(false);
                return team is not null && team == await MacTeamAsync(path, cancellation).ConfigureAwait(false)
                    && await RunAsync("/usr/sbin/spctl", ["--assess", "--type", "open", "--context",
                        "context:primary-signature", path], cancellation).ConfigureAwait(false) is not null;
            }
        }
        catch (Exception error) when (error is IOException or Win32Exception or InvalidOperationException
            or EntryPointNotFoundException or DllNotFoundException)
        {
            return false;
        }

        return false;
    }

    private static async Task<string?> MacTeamAsync(string path, CancellationToken cancellation)
    {
        if (await RunAsync("/usr/bin/codesign", ["--verify", "--strict", "-R=anchor apple generic", path],
            cancellation).ConfigureAwait(false) is null)
        {
            return null;
        }

        string? info = await RunAsync("/usr/bin/codesign", ["-dv", "--verbose=4", path], cancellation).ConfigureAwait(false);
        const string Prefix = "TeamIdentifier=";
        string? team = info?.Split('\n').FirstOrDefault(line => line.StartsWith(Prefix, StringComparison.Ordinal))?[Prefix.Length..];
        return team is { Length: 10 } && team.All(char.IsAsciiLetterOrDigit) ? team : null;
    }

    private static async Task<string?> RunAsync(string tool, string[] arguments, CancellationToken cancellation)
    {
        ProcessStartInfo start = new(tool) { UseShellExecute = false, RedirectStandardError = true };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;
        using CancellationTokenRegistration stop = cancellation.Register(() =>
        {
            try { process.Kill(); }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception) { }
        });
        string result = await process.StandardError.ReadToEndAsync(cancellation).ConfigureAwait(false);
        await process.WaitForExitAsync(cancellation).ConfigureAwait(false);
        return process.ExitCode == 0 ? result : null;
    }
}
