using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;

namespace CvCare.Application;

/// <summary>One local week of due dates. Keep overdue reminders until the user completes them.</summary>
public sealed record AttentionItem(DateOnly On, ApplicationSummary? Application, Opportunity? Vacancy);

public sealed record AttentionList(IReadOnlyList<AttentionItem> Items, int Drafts)
{
    public static AttentionList Build(IReadOnlyList<ApplicationSummary> applications,
        IReadOnlyList<Opportunity> saved, DateOnly today)
    {
        int drafts = 0;
        HashSet<string> submitted = [];
        List<AttentionItem> items = [];
        foreach (var app in applications)
        {
            if (app.Next is { } next && next.On.DayNumber - today.DayNumber <= 7)
            {
                items.Add(new(next.On, app, null));
            }

            if (app.Status == ApplicationStatus.Draft)
            {
                drafts++;
            }
            else if (app.Vacancy is { } url)
            {
                submitted.Add(url);
            }
        }

        foreach (var group in saved.Where(j => !j.Archived).GroupBy(j => j.Group?.ToString() ?? j.Identity))
        {
            if (group.Any(j => submitted.Contains(j.Identity)))
            {
                continue;
            }

            var due = group.Select(j => (Job: j, Date: AdvertCheck.WarnOn(j, today)))
                .Where(pair => pair.Date?.DayNumber - today.DayNumber is >= 0 and <= 7)
                .OrderBy(pair => pair.Date).FirstOrDefault();
            if (due.Date is { } closes)
            {
                items.Add(new(closes, null, due.Job));
            }
        }

        return new([.. items.OrderBy(i => i.On)], drafts);
    }
}
