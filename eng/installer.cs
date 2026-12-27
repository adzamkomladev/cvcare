// From the solution root: dotnet run eng/installer.cs -- 1.0.0
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

if (!OperatingSystem.IsWindows() || args.Length is not (1 or 3) || !Version.TryParse(args[0], out Version? version)
    || version.ToString() != args[0] || version.Major > 255 || version.Minor > 255
    || version.Build is < 0 or > 65535 || version.Revision != -1)
{
    Console.Error.WriteLine("On Windows, supply a three-part release version, e.g. dotnet run eng/installer.cs -- 1.0.0");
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
string msi = Path.Combine(output, $"CvCare-{version}-win-x64.msi");
Run("tool", "restore");
Run("publish", "src/CvCare.Desktop", "-c", "Release", "-r", "win-x64", $"-p:Version={version}", "-o", publish);
Notices(publish);
// The two private TTFs have version numbers but no PE language. Both are deliberately language neutral.
Run("tool", "run", "wix", "--", "build", "eng/installer/CvCare.wxs", "-arch", "x64", "-sw1101",
    "-d", $"Version={version}", "-d", $"Publish={publish}", "-intermediateFolder", Path.Combine(output, "obj"),
    "-o", msi);
// ICE91 warns about per-user paths in machine installations. This MSI only installs for the current user.
Run("tool", "run", "wix", "--", "msi", "validate", msi, "-sice", "ICE91");
using FileStream file = File.OpenRead(msi);
string hash = Convert.ToHexString(SHA256.HashData(file));
File.WriteAllText(msi + ".sha256", $"{hash}  {Path.GetFileName(msi)}\n");
Console.WriteLine($"{msi} ({file.Length:N0} bytes)\nSHA256 {hash}");
return 0;

static void Run(params string[] arguments)
{
    ProcessStartInfo start = new("dotnet") { UseShellExecute = false };
    foreach (string argument in arguments)
    {
        start.ArgumentList.Add(argument);
    }

    using Process process = Process.Start(start)!;
    process.WaitForExit();
    if (process.ExitCode != 0)
    {
        Environment.Exit(process.ExitCode);
    }
}

// Use the actual restored versions including the SDK-selected NativeAOT runtime pack.
static void Notices(string publish)
{
    string folder = Path.Combine(publish, "licenses");
    using JsonDocument assets = JsonDocument.Parse(File.ReadAllBytes("src/CvCare.Desktop/obj/project.assets.json"));
    JsonElement root = assets.RootElement;
    string[] stores = [.. root.GetProperty("packageFolders").EnumerateObject().Select(p => p.Name)];
    JsonElement libraries = root.GetProperty("libraries");
    string Package(string name) => libraries.EnumerateObject()
        .Single(p => p.Name.StartsWith(name + "/", StringComparison.OrdinalIgnoreCase)).Value.GetProperty("path").GetString()!;
    const string Runtime = "Microsoft.NETCore.App.Runtime.NativeAOT.win-x64";
    string runtimeVersion = root.GetProperty("project").GetProperty("frameworks").EnumerateObject().Single().Value
        .GetProperty("downloadDependencies").EnumerateArray().Single(p => p.GetProperty("name").GetString() == Runtime)
        .GetProperty("version").GetString()!.Split(',')[0].TrimStart('[');
    string runtime = Path.Combine(Runtime.ToLowerInvariant(), runtimeVersion);
    string skia = Package("SkiaSharp.NativeAssets.Win32");
    string ui = Package("CushtyUI");

    Copy(runtime, "LICENSE.TXT", "Dotnet.txt");
    Copy(runtime, "THIRD-PARTY-NOTICES.TXT", "Dotnet-notices.txt");
    Copy(skia, "LICENSE.txt", "SkiaSharp.txt");
    Copy(skia, "THIRD-PARTY-NOTICES.txt", "SkiaSharp-notices.txt");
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
