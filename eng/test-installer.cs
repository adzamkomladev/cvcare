#!/usr/bin/env dotnet
#:include installer/Payload.cs
#:include installer/Tool.cs

// Test the actual packages without installing the app or opening the user's workspace.
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using static Tool;

Version version = Version.Parse(args.Single());
string output = Path.GetFullPath("artifacts/installer");
string prefix = Path.Combine(output, $"CvCare-{version}-{RuntimeInformation.RuntimeIdentifier}");
DirectoryInfo temp = Directory.CreateTempSubdirectory("cvcare-test-");
try
{
    if (OperatingSystem.IsWindows())
    {
        Run("msiexec.exe", "/a", prefix + ".msi", "/qn", "/norestart", $"TARGETDIR={temp.FullName}");
        string app = Directory.GetFiles(temp.FullName, "CvCare.exe", SearchOption.AllDirectories).Single();
        Check(Path.GetDirectoryName(app)!, "CvCare.exe", "pdfium.dll");
    }
    else if (OperatingSystem.IsLinux())
    {
        Run("dpkg-deb", "--extract", prefix + ".deb", temp.FullName);
        Run("tar", "-xzf", prefix + ".tar.gz", "-C", temp.FullName);
        Check(Path.Combine(temp.FullName, "usr/lib/cvcare"), "CvCare", "libpdfium.so");
        Check(Path.Combine(temp.FullName, "cvcare"), "CvCare", "libpdfium.so");
    }
    else if (OperatingSystem.IsMacOS())
    {
        string mount = Path.Combine(temp.FullName, "image");
        Run("hdiutil", "attach", "-readonly", "-nobrowse", "-mountpoint", mount, prefix + ".dmg");
        try
        {
            string app = Path.Combine(mount, "CV Care.app");
            Run("codesign", "--verify", "--deep", "--strict", app);
            Check(Path.Combine(app, "Contents/MacOS"), "CvCare", "libpdfium.dylib");
        }
        finally
        {
            Run("hdiutil", "detach", mount);
        }
    }
}
finally
{
    temp.Delete(recursive: true);
}

void Check(string bin, string executable, string pdfium)
{
    string resources = OperatingSystem.IsMacOS() ? Path.Combine(bin, "../Resources") : bin;
    string app = Path.Combine(bin, executable);
    if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(app) & UnixFileMode.UserExecute) == 0)
    {
        throw new InvalidDataException($"Missing execute permission on {app}.");
    }

    foreach (string name in new[] { executable, pdfium })
    {
        string path = Path.Combine(bin, name);
        // codesign changes the bytes on macOS. Verify the bundle signature instead.
        if (new FileInfo(path).Length == 0 || !OperatingSystem.IsMacOS() && !Matches(path, name))
        {
            throw new InvalidDataException($"Invalid packaged binary {path}.");
        }
    }

    // Read fonts through the same path the app uses, including the symlink inside a Mac bundle.
    CheckFiles(bin, "Assets/Fonts", Payload.Fonts);
    CheckFiles(resources, "licenses", Payload.Notices);
    Console.WriteLine($"Verified {app} and its PDF library, fonts and notices.");

    void CheckFiles(string root, string folder, string[] names)
    {
        if (Directory.GetFiles(Path.Combine(root, folder)).Length != names.Length)
        {
            throw new InvalidDataException($"Unexpected number of files in {folder}.");
        }

        foreach (string name in names)
        {
            string relative = Path.Combine(folder, name);
            string installed = Path.Combine(root, relative);
            if (!Matches(installed, relative))
            {
                throw new InvalidDataException($"Missing or changed package file {installed}.");
            }
        }
    }

    bool Matches(string path, string relative)
    {
        using FileStream packaged = File.OpenRead(path);
        using FileStream published = File.OpenRead(Path.Combine(output, "publish", relative));
        return SHA256.HashData(packaged).AsSpan().SequenceEqual(SHA256.HashData(published));
    }
}
