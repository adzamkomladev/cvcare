#!/usr/bin/env dotnet
#:include installer/Payload.cs
#:include installer/Tool.cs
#:include installer/Signing.cs
#:include installer/UnixPackages.cs

// From the solution root: dotnet run eng/installer.cs -- 1.0.0
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

string rid = RuntimeInformation.RuntimeIdentifier;
if (rid is not ("win-x64" or "linux-x64" or "linux-arm64" or "osx-x64" or "osx-arm64"))
{
    Console.Error.WriteLine($"No installer for {rid}.");
    return 1;
}

if (args.Length != 1 && !(OperatingSystem.IsWindows() && args.Length == 3) || !Version.TryParse(args[0], out Version? version)
    || version.ToString() != args[0] || version.Major > 255 || version.Minor > 255
    || version.Build is < 0 or > 65535 || version.Revision != -1)
{
    Console.Error.WriteLine("Supply a three-part release version, e.g. dotnet run eng/installer.cs -- 1.0.0");
    return 1;
}

// A machine with standalone Microsoft tools can pass the MSVC root and the SDK library root explicitly.
if (args is [_, var tools, var libraries])
{
    string vc = Path.GetFullPath(tools);
    string sdk = Path.GetFullPath(libraries);
    string bin = Path.Combine(vc, @"bin\Hostx64\x64");
    if (!File.Exists(Path.Combine(bin, "link.exe")) || !File.Exists(Path.Combine(sdk, @"um\x64\kernel32.lib")))
    {
        Console.Error.WriteLine("Expected the MSVC directory containing bin and lib, and an SDK directory containing um and ucrt.");
        return 1;
    }

    Environment.SetEnvironmentVariable("IlcUseEnvironmentalTools", "true");
    Environment.SetEnvironmentVariable("PATH", bin + ";" + Environment.GetEnvironmentVariable("PATH"));
    Environment.SetEnvironmentVariable("LIB", $@"{vc}\lib\spectre\x64;{vc}\lib\x64;{sdk}\um\x64;{sdk}\ucrt\x64");
}

Directory.SetCurrentDirectory(Path.GetFullPath(Path.Combine(
    AppContext.GetData("EntryPointFileDirectoryPath") as string ?? "eng", "..")));
string output = Path.GetFullPath("artifacts/installer");
string publish = Path.Combine(output, "publish");
string prefix = Path.Combine(output, $"CvCare-{version}-{rid}");
Tool.Run("dotnet", "publish", "src/CvCare.Desktop", "-c", "Release", "-r", rid, $"-p:Version={version}",
    $"-p:CvCareSigned={Signing.Enabled}", "-o", publish);
Notices(publish, rid);
if (OperatingSystem.IsWindows())
{
    string msi = prefix + ".msi";
    Signing.Windows(Path.Combine(publish, "CvCare.exe"));
    Tool.Run("dotnet", "tool", "restore");
    // Private fonts have version numbers but no PE language. Package them as language neutral.
    Tool.Run("dotnet", "tool", "run", "wix", "--", "build", "eng/installer/CvCare.wxs", "-arch", "x64", "-sw1101",
        "-d", $"Version={version}", "-d", $"Publish={publish}", "-intermediateFolder", Path.Combine(output, "obj"),
        "-o", msi);
    // ICE91 warns about per-user paths in machine installations. This MSI only installs for the current user.
    Tool.Run("dotnet", "tool", "run", "wix", "--", "msi", "validate", msi, "-sice", "ICE91");
    Signing.Windows(msi);
    Checksum(msi);
}
else
{
    foreach (string package in UnixPackages.Build(publish, prefix, version, rid))
    {
        Checksum(package);
    }
}

return 0;

static void Checksum(string package)
{
    using FileStream file = File.OpenRead(package);
    string hash = Convert.ToHexString(SHA256.HashData(file));
    File.WriteAllText(package + ".sha256", $"{hash}  {Path.GetFileName(package)}\n");
    Console.WriteLine($"{package} ({file.Length:N0} bytes)\nSHA256 {hash}");
}

// Use the actual restored versions including the SDK-selected NativeAOT runtime pack.
static void Notices(string publish, string rid)
{
    string folder = Path.Combine(publish, "licenses");
    using JsonDocument assets = JsonDocument.Parse(File.ReadAllBytes("src/CvCare.Desktop/obj/project.assets.json"));
    JsonElement root = assets.RootElement;
    string[] stores = [.. root.GetProperty("packageFolders").EnumerateObject().Select(p => p.Name)];
    JsonElement libraries = root.GetProperty("libraries");
    string Package(string name) => libraries.EnumerateObject()
        .Single(p => p.Name.StartsWith(name + "/", StringComparison.OrdinalIgnoreCase)).Value.GetProperty("path").GetString()!;
    string runtimeName = $"Microsoft.NETCore.App.Runtime.NativeAOT.{rid}";
    string runtimeVersion = root.GetProperty("project").GetProperty("frameworks").EnumerateObject().Single().Value
        .GetProperty("downloadDependencies").EnumerateArray().Single(p => p.GetProperty("name").GetString() == runtimeName)
        .GetProperty("version").GetString()!.Split(',')[0].TrimStart('[');
    string runtime = Path.Combine(runtimeName.ToLowerInvariant(), runtimeVersion);
    string ui = Package("CushtyUI");

    Copy(runtime, "LICENSE.TXT", "Dotnet.txt");
    Copy(runtime, "THIRD-PARTY-NOTICES.TXT", "Dotnet-notices.txt");
    Copy(ui, "THIRD-PARTY-NOTICES.md", "CushtyUI-notices.md");
    Copy(ui, "licences/MPL-1.1.txt", "MPL-1.1.txt");
    foreach (string path in Directory.EnumerateFiles("eng/installer/notices", "*.txt"))
    {
        File.Copy(path, Path.Combine(folder, Path.GetFileName(path)), true);
    }

    void Copy(string package, string source, string name)
    {
        string path = stores.Select(store => Path.Combine(store, package, source)).First(File.Exists);
        File.Copy(path, Path.Combine(folder, name), true);
    }
}
