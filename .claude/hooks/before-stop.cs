// Stop hook: work on the code isn't finished until it builds and its tests pass. It runs only when a source file has
// changed since the last run, and never holds Claude back twice over the same code.

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

using JsonDocument input = await JsonDocument.ParseAsync(Console.OpenStandardInput());
bool alreadyHeldBack = input.RootElement.TryGetProperty("stop_hook_active", out JsonElement active)
    && active.ValueKind is JsonValueKind.True;
string root = Environment.GetEnvironmentVariable("CLAUDE_PROJECT_DIR") ?? Directory.GetCurrentDirectory();
string stamp = Path.Combine(root, "artifacts", "last-check.txt");

string newest = NewestChange(root).ToString(CultureInfo.InvariantCulture);
if (File.Exists(stamp) && await File.ReadAllTextAsync(stamp) == newest)
{
    return 0;
}

Directory.CreateDirectory(Path.GetDirectoryName(stamp)!);
await File.WriteAllTextAsync(stamp, newest);
foreach (string command in (string[])["build -v:q -nologo", "test --no-build"])
{
    (int exitCode, string output) = await RunAsync(command, root);
    if (exitCode != 0)
    {
        await Console.Error.WriteLineAsync($"`dotnet {command}` failed. Fix it before finishing.\n{output}");
        return alreadyHeldBack ? 0 : 2;
    }
}

return 0;

static long NewestChange(string root)
{
    string[] kinds = [".cs", ".csproj", ".props", ".targets", ".md", ".json"];
    return ((string[])["src", "tests"])
        .Select(folder => Path.Combine(root, folder))
        .Where(Directory.Exists)
        .SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        .Where(file => kinds.Contains(Path.GetExtension(file)) && !IsBuildOutput(file))
        .Select(file => File.GetLastWriteTimeUtc(file).Ticks)
        .DefaultIfEmpty()
        .Max();
}

static bool IsBuildOutput(string file) =>
    file.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj");

static async Task<(int ExitCode, string Output)> RunAsync(string arguments, string folder)
{
    ProcessStartInfo start = new("dotnet", arguments)
    {
        WorkingDirectory = folder,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    };
    using Process process = Process.Start(start)!;
    Task<string> output = process.StandardOutput.ReadToEndAsync();
    Task<string> errors = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    string[] told = [.. $"{await output}\n{await errors}".Split('\n').Select(line => line.TrimEnd())
        .Where(line => line.Contains("error", StringComparison.Ordinal)
            || line.Contains("failed", StringComparison.OrdinalIgnoreCase)
            || line.Contains("Assert", StringComparison.Ordinal))
        .Distinct()];
    return (process.ExitCode, string.Join('\n', told.Take(30)));
}
