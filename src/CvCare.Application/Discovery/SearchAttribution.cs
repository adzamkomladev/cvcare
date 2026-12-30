using CvCare.Application.Ports;
using CvCare.Domain.Jobs;

namespace CvCare.Application.Discovery;

internal static class SearchAttribution
{
    public static SearchOrigin Capture(SearchPlan? plan, SearchSpec spec, DateTimeOffset now,
        IReadOnlyList<ApplicationSummary> applications)
    {
        string label = spec.Source switch
        {
            CvSource.Profile => "Career profile",
            CvSource.General => "General CV",
            CvSource.Imported => "Imported CV",
            CvSource.Edition => "Saved edits",
            _ => "Checked CV",
        };
        if (spec.ApplicationId is { } id && applications.FirstOrDefault(a => a.Id == id) is { } job)
        {
            string title = string.Join(' ', $"{job.Title} {job.Company}".Split((char[]?)null,
                StringSplitOptions.RemoveEmptyEntries));
            if (title.Length > 0 && !title.Any(char.IsControl))
            {
                label += $" · {string.Concat(title.EnumerateRunes().Take(80))}";
            }
        }

        return new(plan?.Id, plan?.Name ?? "One-off search", label, spec.ApplicationId, now) { Kind = spec.Source };
    }
}
