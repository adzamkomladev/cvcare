using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private string? _detail;
    private string? _manage;
    private bool _pasting;
    private readonly TextEditor _paste = new() { Multiline = true };

    private void CloseDetails()
    {
        _report = _detail = _manage = null;
        _paste.Value = "";
        _pasting = false;
        CloseActions();
    }

    [Command]
    private void CheckDetails(Opportunity job)
    {
        bool open = _detail == job.Identity;
        CloseDetails();
        Hide();
        _comparing = null;
        _detail = open ? null : job.Identity;
    }

    private void SavedStatus(Opportunity job)
    {
        var sources = Kept.Sources(job);
        var candidate = sources.Select(Kept.Suggest).FirstOrDefault(j => j is not null);
        bool expanded = _detail == job.Identity;
        bool managing = _manage == job.Identity;
        if (job.Check is { } || sources.Length > 1 || candidate is not null || expanded || managing || job.Archived)
        {
            using (Row().Gap(10).ItemsCenter().WrapItems())
            {
                if (job.Archived)
                {
                    Button("Restore", ArchiveCommand(job), ButtonKind.Link).Disabled(Busy);
                }
                if (job.Check is { } check)
                {
                    Text($"{Status(check)} · {check.Attempted:d MMM, HH:mm}").Small().Bold(check.NeedsReview).Wrap();
                }
                if (expanded || job.Check is not null)
                {
                    Button(expanded ? "Hide details" : "View details", CheckDetailsCommand(job), ButtonKind.Link).Disabled(Busy);
                }
                if (sources.Length > 1 || candidate is not null || managing)
                {
                    bool flagged = sources.Skip(1).Any(j => j.Check?.NeedsReview == true);
                    string name = managing ? "Hide sources" : candidate is not null ? "Possible match"
                        : flagged ? "Review sources" : $"{sources.Length} sources";
                    Button(name, ManageCommand(job), ButtonKind.Link).Disabled(Busy);
                }
            }
        }

        if (expanded)
        {
            Rule();
            Reading(job);
        }
        if (managing)
        {
            Rule();
            SourceList(job, sources, candidate);
        }
    }

    private static string Status(AdvertCheck check) => check.State switch
    {
        CheckState.Blocked => "Access blocked",
        CheckState.TimedOut => "Site timed out",
        CheckState.Redirected => "Redirect stopped",
        CheckState.Missing => "Page missing",
        CheckState.Different => "Possibly a different job",
        CheckState.Unverified => "Couldn’t verify advert",
        CheckState.Closed => "Closure reported",
        _ when check.Pending => "Deadline changed",
        _ when check.Previous is not null && !check.Acknowledged => "Advert changed",
        CheckState.Baseline => "First reading",
        _ => "Checked",
    };

    private void Reading(Opportunity job)
    {
        if (job.Check is { Latest: { } read } check)
        {
            if (check.State >= CheckState.Unverified)
            {
                Text("Last usable reading · check the source before applying").Bold().Wrap();
            }
            string method = read.Pasted ? "Pasted" : "Read from advert";
            Text($"{method} · {read.ReadAt:d MMM yyyy, HH:mm}").Small().Muted().Wrap();
            if (read.Closure.Length > 0)
            {
                Text($"“{read.Closure}”").Wrap().Bold();
            }

            if (check.Previous is { } before)
            {
                Differences(before, read);
            }
            if (read.Deadline is not null)
            {
                Text($"“{read.DateQuote}”").Wrap();
            }
            else
            {
                Text("No clear closing date in this reading.").Small().Muted().Wrap();
            }

            if (check.Pending && read.Deadline is { } date)
            {
                Text($"Saved deadline · {job.Deadline:d MMM yyyy}").Wrap();
                using (Row().Gap(8).WrapItems())
                {
                    Button($"Use {date:d MMM yyyy}", UseDateCommand(job), ButtonKind.Primary).Disabled(Busy);
                    Button("Keep current date", KeepDateCommand(job)).Disabled(Busy);
                }
            }
            else if (check.Previous is not null && !check.Acknowledged)
            {
                Button("Mark reviewed", AcknowledgeCommand(job)).AlignSelf(Align.Start).Disabled(Busy);
            }
        }
        else
        {
            Text("No verified reading yet. Review the advert or paste the job title, employer and description.").Wrap();
        }

        using (Row().Gap(12).ItemsCenter().WrapItems())
        {
            Button(_pasting ? "Cancel paste" : "Paste advert", PasteModeCommand, ButtonKind.Link).Disabled(Busy);
            if (job.Check is not null)
            {
                Button("Clear history", ClearReadingCommand(job), ButtonKind.Ghost).Disabled(Busy)
                    .Tooltip("Remove the readings and keep the current deadline");
            }
        }
        if (_pasting)
        {
            TextField(_paste, "Include job title and employer", label: "Advert text").MinHeight(100).FillWidth().Disabled(Busy);
            Button("Compare locally", PasteAdvertCommand(job), ButtonKind.Primary).AlignSelf(Align.Start)
                .Disabled(Busy || string.IsNullOrWhiteSpace(_paste.Value) || _paste.Value.Length > 60000);
        }
    }

    private void Differences(JobObservation before, JobObservation read)
    {
        if (before.DateQuote.Length > 0 && before.Deadline != read.Deadline)
        {
            Text($"Previous advert · {before.DateQuote}").Small().Muted().Wrap();
        }
        if (before.Location != read.Location)
        {
            Text($"Location · {Place(before.Location)} → {Place(read.Location)}").Wrap();
        }
        foreach (string line in before.Requirements.Except(read.Requirements))
        {
            Text($"Previously · {line}").Id(line).Muted().Wrap();
        }
        foreach (string line in read.Requirements.Except(before.Requirements))
        {
            Text($"Now · {line}").Id(line).Bold().Wrap();
        }
    }

    private static string Place(string value) => value.Length > 0 ? value : "Unspecified";

    [Command]
    private void UseDate(Opportunity job) => Replace(job, AdvertCheck.Decide(job, true));

    [Command]
    private void KeepDate(Opportunity job) => Replace(job, AdvertCheck.Decide(job, false));

    [Command]
    private void Acknowledge(Opportunity job) => Replace(job, job with { Check = job.Check! with { Acknowledged = true } });

    [Command]
    private void ClearReading(Opportunity job) => Replace(job, job with { Check = null });

    [Command]
    private void PasteMode() => _pasting = !_pasting;

    [Command]
    private void PasteAdvert(Opportunity job)
    {
        Replace(job, AdvertCheck.Observe(job, _paste.Value, workspace.LocalNow, pasted: true));
        _paste.Value = "";
        _pasting = false;
        _read.Remove(job.Identity);
    }
}
