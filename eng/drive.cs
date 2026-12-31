// Runs CvCare with a made-up profile and a stand-in for Claude: no API key, no cost, none of your own data.
//
//   dotnet run eng/drive.cs -- --window                       opens the app
//   dotnet run eng/drive.cs -- "check; shot a.png"            drives it headless; pictures land in artifacts/drive
//   dotnet run eng/drive.cs -- --keep "check"                 the same, with the data the last run left
//
// Paste an advert that mentions Kubernetes and Terraform. The stand-in answers with one good claim, and one that isn't
// true, so that both ways through the checker can be seen. A screenshot is read as such an advert, whatever is in it. To
// draft a profile, write: I'm Ada Example, a backend engineer. I've worked at Globex since March 2021. I moved 12 services
// to Kubernetes. Build the app first: this runs what was last built.

using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

string root = Path.GetFullPath(Path.Combine(AppContext.GetData("EntryPointFileDirectoryPath") as string ?? ".", ".."));
string? installed = args.FirstOrDefault(a => a.StartsWith("--native=", StringComparison.Ordinal))?["--native=".Length..];
bool native = installed is not null || args.Contains("--native");
string app = native ? installed ?? Path.Combine(root, "artifacts", "native", "CvCare.exe")
    : Path.Combine(root, "src", "CvCare.Desktop", "bin", "Debug", "net11.0", "CvCare.dll");
string work = Path.Combine(root, "artifacts", "drive");
string data = Path.Combine(work, "data");
bool window = args.Contains("--window");
string script = args.LastOrDefault(argument => !argument.StartsWith("--", StringComparison.Ordinal)) ?? "check";
if (!File.Exists(app))
{
    Console.Error.WriteLine("Build the app first: dotnet build");
    return 1;
}

if (!args.Contains("--keep") && Directory.Exists(data))
{
    Directory.Delete(data, recursive: true);
}

Directory.CreateDirectory(data);
string profile = Path.Combine(data, "profile.json");
if (!File.Exists(profile))
{
    File.Copy(Path.Combine(root, "samples", "profile.json"), profile);
}

const string Address = "http://127.0.0.1:8917/";
using HttpListener listener = new();
listener.Prefixes.Add(Address);
listener.Start();
Task serving = Task.Run(ServeAsync);

ProcessStartInfo start = new(native ? app : "dotnet") { WorkingDirectory = work };
if (!native)
{
    start.ArgumentList.Add(app);
}
if (!window)
{
    start.ArgumentList.Add("--headless");
    start.ArgumentList.Add("-c");
    start.ArgumentList.Add(script);
}

start.Environment["CVCARE_DATA"] = data;
start.Environment["CVCARE_DRIVE"] = "1";
start.Environment.Remove("OPENAI_API_KEY");
start.Environment.Remove("GEMINI_API_KEY");
start.Environment["ANTHROPIC_API_KEY"] = "stand-in";
start.Environment["ANTHROPIC_BASE_URL"] = Address;
Stopwatch elapsed = Stopwatch.StartNew();
using Process process = Process.Start(start)!;
if (args.Contains("--stats"))
{
    long bytes = 0, resident = 0;
    while (!process.WaitForExit(5))
    {
        try
        {
            process.Refresh();
            bytes = Math.Max(process.PrivateMemorySize64, bytes);
            resident = Math.Max(process.PeakWorkingSet64, resident);
        }
        catch (InvalidOperationException) when (process.HasExited)
        {
            break;
        }
    }

    elapsed.Stop();
    Console.WriteLine(FormattableString.Invariant(
        $"desktop,{elapsed.Elapsed.TotalMilliseconds:F2},{process.TotalProcessorTime.TotalMilliseconds:F2},{bytes},{resident}"));
}
else
{
    await process.WaitForExitAsync();
}
listener.Stop();
await serving;
return process.ExitCode;

async Task ServeAsync()
{
    while (listener.IsListening)
    {
        try
        {
            await ReplyAsync(await listener.GetContextAsync());
        }
        catch (Exception problem) when (problem is HttpListenerException or ObjectDisposedException)
        {
            // The app has closed, or it hung up on this reply.
        }
    }
}

static async Task ReplyAsync(HttpListenerContext context)
{
    using StreamReader reader = new(context.Request.InputStream);
    JsonNode request = JsonNode.Parse(await reader.ReadToEndAsync())!;
    if (request["tools"] is not null)
    {
        const string results = """
            {"stop_reason":"end_turn","usage":{"input_tokens":930,"output_tokens":308,"server_tool_use":{"web_search_requests":2}},
            "content":[{"type":"web_search_tool_result","content":[
            {"type":"web_search_result","url":"https://jobs.example.org/1","title":"Platform engineer at Globex"},
            {"type":"web_search_result","url":"https://jobs.example.org/2","title":"Backend developer at Northwind"}]},
            {"type":"text","citations":[
            {"type":"web_search_result_location","url":"https://jobs.example.org/1","cited_text":"Run Kubernetes in production. Terraform is a plus. Hybrid in Leeds. Closes 2030-05-10."},
            {"type":"web_search_result_location","url":"https://jobs.example.org/2","cited_text":"Build billing services in C# and maintain a public API. Terraform required."}]}]}
            """;
        await Task.Delay(350);
        context.Response.ContentType = "application/json";
        await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(results));
        context.Response.Close();
        return;
    }

    string answer = Answer((string)request["system"]!, (string)request["messages"]![0]!["content"]!.AsArray()[^1]!["text"]!).ToJsonString();
    JsonObject[] events =
    [
        new() { ["type"] = "content_block_start", ["content_block"] = new JsonObject { ["type"] = "text" } },
        new()
        {
            ["type"] = "content_block_delta",
            ["delta"] = new JsonObject { ["type"] = "text_delta", ["text"] = answer },
        },
        new() { ["type"] = "message_delta", ["delta"] = new JsonObject { ["stop_reason"] = "end_turn" } },
        new() { ["type"] = "message_stop" },
    ];
    await Task.Delay(300);
    context.Response.ContentType = "text/event-stream";
    string body = string.Concat(events.Select(entry => $"data: {entry.ToJsonString()}\n\n"));
    await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body));
    context.Response.Close();
}
// What each stage gets back, going by the opening words of its prompt and the first facts it was given.
static JsonNode Answer(string instructions, string input)
{
    string[] done = [.. Regex.Matches(input, @"^\[(\w+)\] done as", RegexOptions.Multiline).Select(m => m.Groups[1].Value)];
    string fact = done.FirstOrDefault() ?? "none";
    string json = instructions switch
    {
        _ when instructions.StartsWith("Prioritise the supplied", StringComparison.Ordinal) => """{"priorities":[{"source":"job2requirement2","quote":"Terraform required."},{"source":"job1advert3","quote":"Hybrid in Leeds."}]}""",
        _ when instructions.StartsWith("Prioritise up to", StringComparison.Ordinal) => """{"changes":[{"before":"Terraform is a plus.","now":"Terraform required.","term":"Terraform"}]}""",
        _ when instructions.Contains("Create five distinct", StringComparison.Ordinal) => """
            {"questions":[{"topic":"Requirement","question":"How would you prepare for a Kubernetes rollout?","source":"advert1","quote":"Kubernetes"},
            {"topic":"Contribution","question":"Which parts of the migration did you personally handle?","source":"fact1","quote":"Helped move"},
            {"topic":"Result","question":"How did the team measure deployment time?","source":"fact1","quote":"deploy time"},
            {"topic":"Gap","question":"How would you get started with Terraform?","source":"advert2","quote":"Terraform"},
            {"topic":"Employer","question":"What would you ask about production reliability?","source":"advert1","quote":"Kubernetes"}]}
            """,
        _ when instructions.Contains("Coach only", StringComparison.Ordinal) =>
            """{"signal":"measurement","followUp":"How did the team measure deployment time?","source":"fact1","quote":"deploy time","answerQuote":"costs"}""",
        _ when instructions.StartsWith("You read job adverts", StringComparison.Ordinal) => """
            {"title":"Platform engineer","company":"Globex","requirements":[
              {"text":"Kubernetes","quote":"Kubernetes","names":["Kubernetes"],"importance":"MustHave"},
              {"text":"Terraform","quote":"Terraform","names":["Terraform"],"importance":"NiceToHave"}]}
            """,
        _ when instructions.StartsWith("You compare", StringComparison.Ordinal) =>
            $$"""{"matches":[{"requirementId":"q1","coverage":"Strong","factIds":["{{fact}}"]}]}""",
        _ when instructions.StartsWith("You write the bullet", StringComparison.Ordinal) => $$"""
            {"claims":[
              {"text":"Cut deploy time by 40% by helping move 12 services to Kubernetes","factIds":["{{fact}}"]},
              {"text":"Led a Terraform migration that saved 60% of costs","factIds":["{{fact}}"]}]}
            """,
        _ when instructions.StartsWith("You write the opening", StringComparison.Ordinal) =>
            $$"""{"claims":[{"text":"I helped move services to Kubernetes.","factIds":["{{fact}}"]}]}""",
        _ when instructions.StartsWith("You copy text", StringComparison.Ordinal) => """
            {"lines":["Platform engineer at Globex","You will run Kubernetes in production.","Terraform is a plus."]}
            """,
        _ when instructions.StartsWith("You sort what", StringComparison.Ordinal) => """
            {"fullName":"Ada Example","headline":"backend engineer","summary":[],
             "roles":[{"title":"backend engineer","employer":"Globex","location":"","dates":"since March 2021",
               "achievements":["I moved 12 services to Kubernetes",
                 "I led a team of 40"]}],
             "education":[],"skills":["Kubernetes","Rust"]}
            """,
        _ => """{"claims":[]}""",
    };
    return JsonNode.Parse(json)!;
}
