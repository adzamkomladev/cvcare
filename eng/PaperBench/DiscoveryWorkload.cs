using CvCare.Application;
using CvCare.Application.Discovery;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Domain.Practice;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace PaperBench;

/// <summary>Extends the 250-job fixture with 750 linked applications and a full Discover inbox.</summary>
internal static class DiscoveryWorkload
{
    public static async Task MeasureAsync(DataFolder folder, Func<string, Func<Task>, Task> measure)
    {
        DateTimeOffset now = DateTimeOffset.Now;
        DateOnly today = DateOnly.FromDateTime(now.DateTime);
        ApplicationStore applications = new(folder);
        PreferencesStore preferences = new(folder);
        var origin = new SearchOrigin(Guid.NewGuid(), "Leeds", "General CV", null, now);
        Opportunity Job(int i) => new($"Engineer {i}", $"https://example.org/jobs/{i}", "Go and Kubernetes")
            { Origin = origin };
        Opportunity[] inbox = [.. Enumerable.Range(0, 100).Select(Job)];
        await preferences.SaveAsync(new Preferences { Discovery = new DiscoveryState { Inbox = inbox } }, default);
        for (int i = 0; i < 750; i++)
        {
            JobPosting advert = new(Sample.AdvertText) { Source = new(Job(i).Url, origin) };
            var job = JobApplication.Start(advert, Sample.Brief, Sample.Cv, now).MoveTo(ApplicationStatus.Applied, now)
                with { Next = new(ReminderKind.FollowUp, today.AddDays(i % 30)) };
            await applications.SaveAsync(SubmissionRecord.Confirm(job, SentVersion.Checked, TemplateCatalog.BuiltIn[0], now), default);
        }

        using Workspace workspace = new(new ProfileStore(folder), applications, preferences, TimeProvider.System);
        await measure("linked-history-1000", () => workspace.LoadAsync(default));
        if (workspace.Applications.Count != 1000 || workspace.Unreadable != 0)
        {
            throw new InvalidOperationException("Failed to load synthetic applications.");
        }

        await measure("outcomes-1000", () =>
        {
            var report = OutcomeReport.Build(workspace.Applications.Select(a => a.Entry).OfType<OutcomeEntry>(), today);
            if (report.Total.Jobs.Count != 750 || report.Groups.Count != 1)
            {
                throw new InvalidOperationException("Unexpected synthetic outcomes.");
            }

            return Task.CompletedTask;
        });

        JobApplication example = JobApplication.Start(new(Sample.AdvertText), Sample.Brief, Sample.Cv, now);
        await measure("interview-brief", () =>
        {
            var cv = Editions.Create(example.Cv, TemplateCatalog.BuiltIn[0]);
            var brief = InterviewBrief.Prepare(example, PracticeCopy.Checked, cv, Sample.Profile);
            if (brief is null || Rehearsal.Questions(brief, InterviewFocus.Technical).Length != 5)
            {
                throw new InvalidOperationException("Practice questions unavailable.");
            }

            return Task.CompletedTask;
        });

        await measure("attention-1000", () =>
        {
            if (AttentionList.Build(workspace.Applications, [], today) is not { Items.Count: 200, Drafts: 250 })
            {
                throw new InvalidOperationException("The next seven days and today should include 200 reminders.");
            }

            return Task.CompletedTask;
        });
        await measure("link-inbox-100", () =>
        {
            foreach (var job in workspace.Preferences.Discovery.Inbox)
            {
                var match = workspace.History.ForVacancy(job.Identity).Single();
                if (workspace.History.Find(match.Id) is not null)
                {
                    throw new InvalidOperationException("Linking unexpectedly opened a CV.");
                }
            }

            return Task.CompletedTask;
        });

        await PreferenceWorkload.MeasureAsync(measure, now);

        // Exercise many near-matches with distinct employer references, plus actual repeated posts.
        Opportunity[] saved = [.. Enumerable.Range(0, 1000).Select(i => AdvertCheck.Observe(
            Job(i) with { Title = "Engineer at Example" },
            $"Engineer at Example\nJob ID: ENG-{i % 950}\nExperience with distributed systems required.", now))];
        await measure("shortlist-1000", () =>
        {
            Shortlist list = new(saved);
            if (list.Active.Count(j => list.Suggest(j) is not null) != 100)
            {
                throw new InvalidOperationException("Unexpected matches in synthetic shortlist.");
            }
            return Task.CompletedTask;
        });

        await measure("save-checks-1000", () => preferences.SaveAsync(new Preferences { SavedJobs = saved }, default));
        await measure("load-checks-1000", () => preferences.LoadAsync(default));

        string backup = Path.Combine(folder.Path, "synthetic.cvcare");
        await workspace.BackupAsync(folder.Documents, backup, Guid.NewGuid().ToString(), default);
        Console.WriteLine($"Synthetic encrypted backup: {new FileInfo(backup).Length} bytes");
    }
}
