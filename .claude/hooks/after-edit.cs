// PostToolUse hook: tells Claude at once about what a build would refuse later, or wouldn't notice at all.
// It reads the hook's JSON on stdin. Exit code 2 puts stderr in front of Claude; the edit itself stands.

using System.Text.Json;
using System.Text.RegularExpressions;

const int MaxLines = 200;

using JsonDocument input = await JsonDocument.ParseAsync(Console.OpenStandardInput());
if (!input.RootElement.TryGetProperty("tool_input", out JsonElement tool)
    || !tool.TryGetProperty("file_path", out JsonElement value)
    || value.GetString() is not { } path
    || !path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
    || !File.Exists(path))
{
    return 0;
}

string text = await File.ReadAllTextAsync(path);
string file = path.Replace('\\', '/');
List<string> problems = [];

int lines = text.TrimEnd().Count(character => character == '\n') + 1;
if (lines > MaxLines)
{
    problems.Add($"It has {lines} lines and the limit is {MaxLines}. Split it by responsibility, not by line count.");
}

if (Regex.IsMatch(text, @"\.(Result|GetAwaiter\(\)\.GetResult\(\))\b(?!\s*=)|\.Wait\(\)"))
{
    problems.Add("It waits on a task. Await it: on the app's thread, waiting hangs the window.");
}

if (Regex.IsMatch(text, @"#pragma warning disable|SuppressMessage\("))
{
    problems.Add("It suppresses a warning. Fix the cause, or change the rule in .editorconfig with the reason.");
}

if (file.Contains("/src/CvCare.Domain/", StringComparison.Ordinal)
    && Regex.IsMatch(text, @"DateTime(Offset)?\.(Utc)?Now|\bFile\.|\bHttpClient\b"))
{
    problems.Add("The domain does no I/O and reads no clock. Pass the value in.");
}

if (problems.Count == 0)
{
    return 0;
}

Console.Error.WriteLine($"{Path.GetFileName(path)}:\n- {string.Join("\n- ", problems)}");
return 2;
