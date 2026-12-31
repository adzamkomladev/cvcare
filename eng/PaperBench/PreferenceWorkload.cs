using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;

namespace PaperBench;

internal static class PreferenceWorkload
{
    public static async Task MeasureAsync(Func<string, Func<Task>, Task> measure, DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.Date);
        JobPreferences preferences = new(Guid.NewGuid(), "Remote roles",
        [
            new(JobField.Workplace, ImportanceLevel.Required, "Remote"),
            new(JobField.Eligibility, ImportanceLevel.Required, "Ghana"),
            new(JobField.Salary, ImportanceLevel.Required, "USD 70000/year"),
            new(JobField.Sponsorship, ImportanceLevel.Preferred, "Yes"),
            new(JobField.Schedule, ImportanceLevel.Avoid, "Weekend"),
        ]);

        Opportunity[] sample = [.. Enumerable.Range(0, 5000).Select(i => AdvertCheck.Observe(
            new("Engineer at Example", $"https://example.org/test/{i}", "Go"),
            $"Engineer at Example\n{(i % 2 == 0 ? "Hybrid" : "Remote worldwide")}. USD {65 + i % 20}k/year. Go required. Terraform preferred.", now))];
        HashSet<string> terms = ["Go"];
        IEnumerable<JobAssessment> Assess(int count)
        {
            PreferenceAssessment assessment = new();
            return sample.Take(count).Select(job => JobAssessment.Build([job], preferences, terms, terms, assessment));
        }
        foreach (int count in new[] { 100, 1000, 5000 })
        {
            await measure($"assess-and-rank-{count}", () =>
            {
                var sorted = JobAssessment.Prioritise(Assess(count), a => a, today).ToArray();
                if (sorted[0].Confirmed != 3 || sorted[^1].Conflicts != 2)
                {
                    throw new InvalidOperationException("Priority order changed.");
                }
                return Task.CompletedTask;
            });
        }
        await measure("prepare-comparison-4", () =>
        {
            ShortlistReview draft = new([.. Assess(4)], _ => "Developed Go services.");
            if (!draft.Ready(new HashSet<int>()))
            {
                throw new InvalidOperationException("Missing comparison fields.");
            }
            return Task.CompletedTask;
        });
    }
}
