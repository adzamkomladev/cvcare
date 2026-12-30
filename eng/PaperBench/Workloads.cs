using System.Diagnostics;
using System.Globalization;
using System.Net;
using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Chat;
using CvCare.Infrastructure.SignIn;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace PaperBench;

/// <summary>Release diagnostics. All storage and HTTP requests are isolated from the desktop.</summary>
internal static class Workloads
{
    public static async Task<int> RunAsync()
    {
        DirectoryInfo temp = Directory.CreateTempSubdirectory("cvcare-bench-");
        List<string> rows = ["Workload,MedianMs,MedianAllocatedBytes"];
        try
        {
            DataFolder folder = new(temp.FullName, new DocumentCipher(new Keys()));
            ProfileStore profile = new(folder);
            PreferencesStore settings = new(folder);
            ApplicationStore applications = new(folder);
            await profile.SaveAsync(Sample.Profile, default);
            await settings.SaveAsync(new Preferences(), default);
            JobPosting advert = new(Sample.AdvertText);
            for (int i = 0; i < 250; i++)
            {
                var job = JobApplication.Start(advert, Sample.Brief, Sample.Cv, DateTimeOffset.UtcNow) with
                {
                    Edition = Editions.Create(Sample.Cv, PaperStyle.Modern),
                };
                await applications.SaveAsync(job, default);
            }

            List<double> profileReady = [];
            await Measure("history-250", async () =>
            {
                using Workspace workspace = new(profile, applications, settings, TimeProvider.System);
                long start = Stopwatch.GetTimestamp();
                await workspace.LoadAsync(default, () => profileReady.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds));
                if (workspace.Applications.Count != 250 || workspace.Unreadable > 0)
                {
                    throw new InvalidOperationException("Failed to load history.");
                }
            });
            double ready = profileReady.Skip(1).Order().ElementAt(4);
            rows.Add(string.Create(CultureInfo.InvariantCulture, $"profile-ready-250,{ready:F3},"));

            await DiscoveryWorkload.MeasureAsync(folder, Measure);

            await Measure("offline", () =>
            {
                if (OfflineTailor.Tailor(Sample.Profile, advert, default) is not TailoredJob)
                {
                    throw new InvalidOperationException("Local match failed.");
                }

                return Task.CompletedTask;
            });

            using HttpClient client = new(new Sink());
            using CompletionsClient chat = new(client, new Uri("https://example.invalid"), new Keys(), false);
            byte[] bytes = new byte[1_500_000];
            new Random(23).NextBytes(bytes);
            SamplePicture.Header().CopyTo(bytes, 0);
            if (Picture.From(bytes) is not Picture picture)
            {
                throw new InvalidOperationException("Invalid fixture.");
            }

            ModelRequest request = new("Read", "Advert", """{"type":"object"}""", Effort.Low)
                { Pictures = [picture, picture, picture, picture] };
            await Measure("chat-6MB", () => new ChatModel(chat, "test").AskAsync(request, default));
            await Measure("responses-6MB", () => new ResponsesModel(client, _ => Task.FromResult<string?>("stand-in"), "test")
                .AskAsync(request, default));
            Directory.CreateDirectory("artifacts/bench");
            File.WriteAllLines("artifacts/bench/workloads.csv", rows);
            return 0;
        }
        finally
        {
            temp.Delete(true);
        }

        async Task Measure(string label, Func<Task> work)
        {
            await work();
            List<double> ms = [];
            List<long> bytes = [];
            for (int round = 0; round < 9; round++)
            {
                long start = GC.GetTotalAllocatedBytes(true);
                long time = Stopwatch.GetTimestamp();
                await work();
                ms.Add(Stopwatch.GetElapsedTime(time).TotalMilliseconds);
                bytes.Add(GC.GetTotalAllocatedBytes(true) - start);
            }

            string row = string.Create(CultureInfo.InvariantCulture, $"{label},{ms.Order().ElementAt(4):F3},{bytes.Order().ElementAt(4)}");
            Console.WriteLine(row);
            rows.Add(row);
        }
    }

    private sealed class Keys : IApiKeyStore
    {
        private string? _key;
        public bool CanSave => true;
        public ApiKeySource Source => ApiKeySource.None;
        public string? Read() => _key;
        public void Save(string key) => _key = key;
        public void Delete() => _key = null;
    }

    private sealed class Sink : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            request.Content?.Headers.ContentLength is >= 8_000_000
                ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest))
                : throw new InvalidOperationException("Missing screenshots.");
    }
}
