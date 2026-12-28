using System.Diagnostics;
using System.Globalization;
using System.Text;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Infrastructure.Import;
using CvCare.Infrastructure.Paper;
using PaperBench;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args is ["workloads"])
{
    return await Workloads.RunAsync();
}

if (args is ["fonts", string proof])
{
    return await FontProof.RunAsync(proof);
}

if (args is ["compare", string before, string after])
{
    return Comparison.Run(before, after);
}

if (args.Length != 1)
{
    Console.Error.WriteLine("Pass an output folder, or compare and two output folders.");
    return 2;
}

string folder = Directory.CreateDirectory(args[0]).FullName;
var samples = Corpus.All().ToArray();
using Process process = Process.GetCurrentProcess();
Paper paper = new();
Stopwatch watch = Stopwatch.StartNew();
_ = paper.Plan(samples[0].Document);
double coldPlan = watch.Elapsed.TotalMilliseconds;
const int Rounds = 25;
List<double> layout = [];
layout.EnsureCapacity(samples.Length * Rounds);
TimeSpan planStart = process.TotalProcessorTime;
long allocated = GC.GetTotalAllocatedBytes(true);
for (int i = 0; i < Rounds; i++)
{
    foreach (var sample in samples)
    {
        watch.Restart();
        _ = paper.Plan(sample.Document);
        layout.Add(watch.Elapsed.TotalMilliseconds);
    }
}

long perLayout = (GC.GetTotalAllocatedBytes(true) - allocated) / layout.Count;
process.Refresh();
long planPeak = process.PeakWorkingSet64;
long planPrivate = process.PeakPagedMemorySize64;
double planCpu = (process.TotalProcessorTime - planStart).TotalMilliseconds;
watch.Restart();
await paper.ExportAsync(samples[0].Document, Path.Combine(folder, "warmup.tmp"), CancellationToken.None);
double coldExport = watch.Elapsed.TotalMilliseconds;
List<double> exports = [];
exports.EnsureCapacity(samples.Length);
TimeSpan exportStart = process.TotalProcessorTime;
allocated = GC.GetTotalAllocatedBytes(true);
foreach (var (name, document) in samples)
{
    watch.Restart();
    await paper.ExportAsync(document, Path.Combine(folder, name + ".pdf"), CancellationToken.None);
    exports.Add(watch.Elapsed.TotalMilliseconds);
}

long perExport = (GC.GetTotalAllocatedBytes(true) - allocated) / samples.Length;
process.Refresh();
double exportCpu = (process.TotalProcessorTime - exportStart).TotalMilliseconds;
File.WriteAllLines(Path.Combine(folder, "cases.csv"),
    samples.Select((s, i) =>
        $"{s.Name},{Median([.. layout.Where((_, n) => n % samples.Length == i)]):F5},{exports[i]:F5}," +
        new FileInfo(Path.Combine(folder, s.Name + ".pdf")).Length).Prepend("Sample,LayoutMedianMs,ExportMs,PdfBytes"));
Console.WriteLine($"paper,{coldPlan:F4},{Median(layout):F5},{P95(layout):F5},{layout.Sum():F2},{planCpu:F2}," +
    $"{perLayout},{planPeak},{planPrivate},{coldExport:F3},{Median(exports):F4},{P95(exports):F4}," +
    $"{exports.Sum():F2},{exportCpu:F2},{perExport},{process.PeakWorkingSet64},{process.PeakPagedMemorySize64}");
ResumeReader reader = new();
long bytes = 0;
int pages = 0;
int bad = 0;
foreach (var (name, document) in samples)
{
    string stem = Path.Combine(folder, name);
    PrintPlan plan = paper.Plan(document);
    pages += plan.Pages.Count;
    bytes += new FileInfo(stem + ".pdf").Length;
    File.WriteAllLines(stem + ".plan", Geometry(plan));
    string visible = string.Concat(plan.Pages.SelectMany(p => p.Texts).Select(t => t.Text));
    ReadResult result = await reader.ReadAsync(stem + ".pdf", CancellationToken.None);
    string extracted = result is SourceText source ? source.Text : "";
    File.WriteAllText(stem + ".txt", extracted);
    if (Compact(visible) != Compact(extracted))
    {
        Console.WriteLine($"Check extraction order / characters in {name}.");
        bad++;
    }
}

Console.WriteLine($"files={samples.Length} pages={pages} pdf_bytes={bytes} nonspace_text_mismatches={bad}");
return bad == 0 ? 0 : 1;

static double P95(List<double> sorted) => sorted[(int)Math.Ceiling(sorted.Count * 0.95) - 1];

static string Compact(string value) => string.Concat(value.Normalize(NormalizationForm.FormC).Where(c => !char.IsWhiteSpace(c)));

static double Median(List<double> values)
{
    values.Sort();
    return (values[(values.Count - 1) / 2] + values[values.Count / 2]) / 2;
}

static IEnumerable<string> Geometry(PrintPlan plan)
{
    foreach (PrintPage page in plan.Pages)
    {
        yield return $"P {plan.Width} {plan.Height}";
        foreach (PrintBlock block in page.Blocks)
        {
            yield return $"B {block}";
        }

        foreach (PrintText t in page.Texts)
        {
            yield return $"T {t.Face} {t.Size} {t.X:F3} {t.Baseline:F3} {t.Width:F3} {t.Color} {t.Text}";
        }
    }
}
