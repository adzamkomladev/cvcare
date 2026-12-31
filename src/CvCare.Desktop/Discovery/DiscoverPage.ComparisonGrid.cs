using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private void BuildMatrix()
    {
        _columns = [.. _chosenJobs.Select(id => _rows.FirstOrDefault(r => r.Match.Job.Identity == id)).OfType<Listing>()];
        _matrix.Clear();
        void Add(string name, Func<Listing, string> value) => _matrix.Add((name, [.. _columns.Select(value)]));
        Add("Pay", r => Detail(r, JobField.Salary, JobField.BasePay, JobField.TotalPay));
        Add("Workplace", r => Detail(r, JobField.Workplace));
        Add("Eligibility", r => Detail(r, JobField.Eligibility));
        Add("Location", r => Detail(r, JobField.Location));
        Add("Employment", r => Detail(r, JobField.Employment));
        Add("Sponsorship", r => Detail(r, JobField.Sponsorship));
        Add("Required terms", r => Coverage(r.Assessment, false));
        Add("Desirable terms", r => Coverage(r.Assessment, true));
        Add("Evidence to check", r => Missing(r.Assessment));
        if (ActiveProfile is not null)
        {
            Add("Preferences", r => PreferenceSummary(r.Assessment));
        }
        Add("Closing date", r => r.Match.Signals.Deadline is { } due
            ? $"{due:d MMM yyyy}{(r.Assessment.Job.Check?.Pending == true ? " · confirm" : "")}" : "Unknown");
        Add("Application", r => r.Linked.Length == 0 ? "None" : string.Join(", ", r.Linked.Select(a => a.Status)));
        Add("Next step", r => r.Assessment.Next);
    }

    private static string PreferenceSummary(JobAssessment fit)
    {
        List<string> parts = [];
        if (fit.Confirmed > 0)
        {
            parts.Add($"{fit.Confirmed} met");
        }
        if (fit.Unknown > 0)
        {
            parts.Add($"{fit.Unknown} to confirm");
        }
        if (fit.Conflicts > 0)
        {
            parts.Add(fit.Conflicts == 1 ? "1 conflict" : $"{fit.Conflicts} conflicts");
        }
        return parts.Count == 0 ? "No required conditions" : string.Join(" · ", parts);
    }

    private string Detail(Listing row, params ReadOnlySpan<JobField> fields)
    {
        var job = row.Assessment.Job;
        foreach (var corrected in job.Conditions?.Corrections ?? [])
        {
            if (fields.Contains(corrected.Field))
            {
                return corrected.Value + " · confirmed";
            }
        }

        HashSet<string> values = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (var source in Kept.Sources(job))
        {
            if (source.Check is not { State: < CheckState.Closed })
            {
                continue;
            }
            foreach (var detail in source.Conditions?.Evidence ?? [])
            {
                if (fields.Contains(detail.Field))
                {
                    values.Add(detail.Value.TrimEnd('.'));
                }
            }
        }
        return values.Count switch { 0 => "Unknown", 1 => values.First(), _ => "Review sources" };
    }

    private static string Coverage(JobAssessment fit, bool desired)
    {
        var (count, total) = fit.Coverage(desired);
        return !fit.Checked || total == 0 ? "Unconfirmed" : $"{count} of {total} matched";
    }

    private static string Missing(JobAssessment fit)
    {
        var lines = fit.Requirements.Where(r => !r.InCv && !r.Ignored).Select(r => r.Quote).ToArray();
        return !fit.Checked || fit.Requirements.Length == 0 ? "Review advert"
            : lines.Length == 0 ? "No flagged gaps" : string.Join(" ", lines.Take(2));
    }

    private static bool Different(string[] values) => values.Any(value => value != values[0]);

    private void ComparisonGrid()
    {
        using (Row().Gap(14))
        {
            Text("Vacancy").Small().Muted().Width(128);
            foreach (var row in _columns)
            {
                Text(row.Match.Job.Title).Id(row.Match.Job.Identity).Bold().Share().Wrap();
            }
        }

        foreach (var (label, values) in _matrix)
        {
            if (!_differences || Different(values))
            {
                using (Column(id: label).Gap(9))
                {
                    Rule();
                    using (Row().Gap(14))
                    {
                        Text(label).Small().Muted().Width(128).Wrap();
                        foreach (var (i, value) in values.Index())
                        {
                            Text(value).Id(i).Bold(label == "Next step").Share().Wrap();
                        }
                    }
                }
            }
        }

        using (Row().Gap(14))
        {
            Text("Actions").Small().Muted().Width(128);
            foreach (var row in _columns)
            {
                using (Column(id: row.Match.Job.Identity).Share())
                {
                    CompareActions(row);
                }
            }
        }
    }
}
