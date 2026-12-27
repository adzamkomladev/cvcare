using System.ComponentModel;
using System.Diagnostics;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Security;

/// <summary>Linux Secret Service via libsecret. A secret travels only through redirected pipes.</summary>
internal static class SecretService
{
    private const string Tool = "/usr/bin/secret-tool";

    public static bool Available => OperatingSystem.IsLinux() && File.Exists(Tool);

    public static string? Read(string name) => Run("lookup", name, null);
    public static void Write(string name, string secret) => Run("store", name, secret);
    public static void Delete(string name) => Run("clear", name, null);

    private static string? Run(string verb, string name, string? value)
    {
        ProcessStartInfo info = new(Tool)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        info.ArgumentList.Add(verb);
        if (value is not null)
        {
            info.ArgumentList.Add("--label=CvCare");
        }

        info.ArgumentList.Add("application");
        info.ArgumentList.Add("CvCare");
        info.ArgumentList.Add("name");
        info.ArgumentList.Add(name);
        try
        {
            using Process process = Process.Start(info) ?? throw Unavailable();
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> errors = process.StandardError.ReadToEndAsync();
            if (value is not null)
            {
                process.StandardInput.Write(value);
            }

            process.StandardInput.Close();
            if (!process.WaitForExit(15_000))
            {
                process.Kill();
                throw Unavailable();
            }

            if (process.ExitCode == 1 && verb != "store" && errors.GetAwaiter().GetResult().Length == 0)
            {
                return null;
            }

            return process.ExitCode == 0 ? output.GetAwaiter().GetResult().TrimEnd('\r', '\n') : throw Unavailable();
        }
        catch (Exception error) when (error is IOException or Win32Exception or InvalidOperationException)
        {
            throw Unavailable();
        }
    }

    private static StorageException Unavailable() => new("Unlock your Linux keyring and try again.");
}
