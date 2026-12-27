using System.Diagnostics;

namespace PaperBench;

/// <summary>Render independently with Poppler. Every page counts, including any additional or missing pages.</summary>
internal static class Comparison
{
    public static int Run(string before, string after)
    {
        int plans = 0, texts = 0, pages = 0;
        long pixels = 0, changes = 0, totalDelta = 0;
        List<string> results = ["Document,Page,Pixels,ChangedByOver32,MeanChannelDelta"];
        foreach (var (name, _) in Corpus.All())
        {
            string left = Path.Combine(before, name);
            string right = Path.Combine(after, name);
            if (File.ReadAllText(left + ".plan") != File.ReadAllText(right + ".plan"))
            {
                Console.WriteLine($"Layout differs in {name}");
                plans++;
            }

            if (File.ReadAllText(left + ".txt") != File.ReadAllText(right + ".txt"))
            {
                Console.WriteLine($"Extracted text differs in {name}");
                texts++;
            }

            using Frames a = new(left);
            using Frames b = new(right);
            int expected = File.ReadLines(left + ".plan").Count(l => l.StartsWith("P ", StringComparison.Ordinal));
            if (a.Files.Length != expected || b.Files.Length != expected)
            {
                throw new InvalidDataException($"Page count mismatch in {name}");
            }

            for (int i = 0; i < expected; i++)
            {
                var (count, changed, difference) = Compare(a.Files[i], b.Files[i]);
                pixels += count;
                changes += changed;
                totalDelta += difference;
                pages++;
                results.Add($"{name},{i + 1},{count},{changed},{difference / (3d * count):F5}");
            }
        }

        File.WriteAllLines(Path.Combine(after, "comparison.csv"), results);
        Console.WriteLine($"plan_diffs={plans} text_diffs={texts} pages={pages} pixels={pixels} " +
            $"changed_by_over_32={100d * changes / pixels:F4}% mean_channel_delta={totalDelta / (3d * pixels):F5} " +
            $"total_channel_delta={totalDelta}");
        return plans == 0 && texts == 0 ? 0 : 1;
    }

    private static (int Pixels, int Changed, long Difference) Compare(string left, string right)
    {
        byte[] a = File.ReadAllBytes(left);
        byte[] b = File.ReadAllBytes(right);
        int start = 0;
        for (int line = 0; line < 3; line++)
        {
            start = Array.IndexOf(a, (byte)'\n', start) + 1;
        }

        if (a.Length != b.Length || !a.AsSpan(0, start).SequenceEqual(b.AsSpan(0, start)) ||
            !a.AsSpan().StartsWith("P6\n"u8) || !a.AsSpan(0, start).EndsWith("255\n"u8) || (a.Length - start) % 3 != 0)
        {
            throw new InvalidDataException($"Different dimensions or unexpected PPM header in {left}");
        }

        long delta = 0;
        int changed = 0;
        for (int i = start; i < a.Length; i += 3)
        {
            int red = Math.Abs(a[i] - b[i]);
            int green = Math.Abs(a[i + 1] - b[i + 1]);
            int blue = Math.Abs(a[i + 2] - b[i + 2]);
            delta += red + green + blue;
            if (Math.Max(red, Math.Max(blue, green)) > 32)
            {
                changed++;
            }
        }

        return ((a.Length - start) / 3, changed, delta);
    }

    private sealed class Frames : IDisposable
    {
        private readonly string _dir = Directory.CreateTempSubdirectory("cvcare-render-").FullName;
        public string[] Files { get; }

        public Frames(string stem)
        {
            ProcessStartInfo start = new("pdftoppm")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                ArgumentList = { "-r", "144", stem + ".pdf", Path.Combine(_dir, "page") },
            };
            using Process worker = Process.Start(start)!;
            worker.WaitForExit();
            if (worker.ExitCode != 0)
            {
                throw new InvalidDataException($"Poppler failed for {stem}");
            }

            Files = [.. Directory.GetFiles(_dir, "*.ppm").Order(StringComparer.Ordinal)];
        }

        public void Dispose()
        {
            foreach (string path in Files)
            {
                File.Delete(path);
            }

            Directory.Delete(_dir);
        }
    }
}
