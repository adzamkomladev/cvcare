// Run from the prototype root with both published builds. See docs/paper-benchmark.md.
using System.Diagnostics;
using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string[] templates = ["Modern", "Technical", "Executive", "Compact", "Graduate", "Editorial", "Portfolio", "Classic"];
string tour = "theme light; size 1360 1000; click \"Templates\" tab; wait \"Page 1\" 5; settle; check; " +
    string.Join("; ", templates.Select(t => $"click \"{t}\" button; wait \"Page 1\" 5; advance 0.2; settle; check"));
string folder = Directory.CreateDirectory("artifacts/results").FullName;
string desktop = Path.Combine(folder, "desktop.csv");
string paper = Path.Combine(folder, "paper.csv");
string ext = OperatingSystem.IsWindows() ? ".exe" : "";
File.WriteAllText(desktop, "Build,Round,Kind,WallMs,CpuMs,PrivateBytes,PeakWorkingSet\n");
File.WriteAllText(paper, "Build,Round,Kind,FirstPlanMs,MedianPlanMs,P95PlanMs,TotalPlanMs,PlanCpuMs,AllocPerPlan," +
    "PlanPeakWorkingSet,PlanPeakCommit,FirstExportMs,MedianExportMs,P95ExportMs,TotalExportMs,ExportCpuMs," +
    "AllocPerExport,ExportPeakWorkingSet,ExportPeakCommit\n");

string[] labels = ["Skia", "PDFium"];
foreach (string label in labels)
{
    foreach (string exe in new[] { Bench(label), Desktop(label) })
    {
        if (!File.Exists(exe))
        {
            Console.Error.WriteLine($"Missing {exe}");
            return 1;
        }
    }
}

// One rehearsal before measurement. Alternate first-run order in each pair.
foreach (string kind in new[] { "paper", "desktop" })
{
    for (int round = 0; round <= 8; round++)
    {
        foreach (string label in round % 2 == 1 ? labels : labels.Reverse())
        {
            string output = Path.Combine(folder, label);
            string result = kind == "paper"
                ? Run(Bench(label), output)
                : Run("dotnet", "run", "eng/drive.cs", "--", "--stats", "--native=" + Desktop(label), tour);
            if (kind == "desktop" && result.Split("no problems", StringSplitOptions.None).Length != 10)
            {
                throw new InvalidDataException(result);
            }

            if (round == 0)
            {
                continue;
            }

            string row = result.Split('\n').Single(l => l.StartsWith(kind + ",", StringComparison.Ordinal)).Trim();
            Console.WriteLine($"{label},{round},{row}");
            File.AppendAllText(kind == "paper" ? paper : desktop, $"{label},{round},{row}\n");
            if (kind == "paper")
            {
                File.Copy(Path.Combine(output, "cases.csv"), Path.Combine(output, $"cases-{round}.csv"), true);
            }
        }
    }
}

Console.WriteLine(Run(Bench("PDFium"), "compare", Path.Combine(folder, "Skia"), Path.Combine(folder, "PDFium")));
return 0;

string Location(string label) => label == "Skia" ? "artifacts/baseline" : "artifacts";
string Bench(string label) => Path.GetFullPath(Path.Combine(Location(label), "bench", "PaperBench" + ext));
string Desktop(string label) => Path.GetFullPath(Path.Combine(Location(label), "native", "CvCare" + ext));

static string Run(string name, params string[] args)
{
    ProcessStartInfo start = new(name) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
    foreach (string arg in args)
    {
        start.ArgumentList.Add(arg);
    }

    using Process process = Process.Start(start)!;
    string output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    if (process.ExitCode != 0)
    {
        throw new InvalidOperationException($"{name} exited with {process.ExitCode}. {output}");
    }

    return output;
}
