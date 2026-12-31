using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private void Reading(Opportunity job)
    {
        if (_previewing && job.Check is { } preview)
        {
            BriefControl(preview);
            return;
        }

        if (job.Check is { Latest: { } read } check)
        {
            if (check.State >= CheckState.Unverified)
            {
                Text($"Last usable reading · {read.ReadAt:d MMM yyyy, HH:mm}").Bold().Wrap();
            }

            if (read.Closure.Length > 0)
            {
                Text($"“{read.Closure}”").Wrap().Bold();
            }

            if (check.Previous is { } before)
            {
                Differences(before, read);
            }
            string method = read.Pasted ? "Pasted text" : "Advert";
            if (read.Deadline is not null)
            {
                Text($"{method} · “{read.DateQuote}”").Small().Wrap();
            }
            else
            {
                Text("No clear closing date in this reading.").Small().Muted().Wrap();
            }

            if (check.Proposal?.Closes is { } date)
            {
                if (read.Deadline is null)
                {
                    Text($"Earlier reading · “{check.ProposalQuote}”").Wrap();
                }
                using (Row().Gap(8).WrapItems())
                {
                    Button($"Use {date:d MMM yyyy}", UseDateCommand(job), ButtonKind.Primary).Disabled(Busy);
                    Button($"Keep {job.Deadline:d MMM yyyy}", KeepDateCommand(job), label: "Keep current date").Disabled(Busy);
                }
            }
            else if (!check.Acknowledged && check.Previous is not null)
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
            if (job.Check is { } current && !_pasting)
            {
                BriefControl(current);
                if (job.Conditions is { Evidence.Length: > 0 } && _rows.Any(r => r.Match.Job.Identity == job.Identity))
                {
                    Button("Review job details", AssessJobCommand(job), ButtonKind.Link).Disabled(Busy);
                }
            }
            Button(_pasting ? "Cancel paste" : "Paste advert", PasteModeCommand, ButtonKind.Link).Disabled(Busy);
        }
        if (_pasting)
        {
            TextField(_paste, "Include job title and employer", label: "Advert text").Height(100).FillWidth().Disabled(Busy);
            Button("Compare locally", PasteAdvertCommand(job), ButtonKind.Primary).AlignSelf(Align.Start)
                .Disabled(Busy || string.IsNullOrWhiteSpace(_paste.Value) || _paste.Value.Length > 60000);
        }
    }

    private void Differences(JobObservation before, JobObservation read)
    {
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
    private void ClearReading(Opportunity job)
    {
        CloseDetails();
        _read.Remove(job.Identity);
        _observations.Remove(job.Identity);
        var kept = job.Conditions is { Corrections.Length: > 0 } terms ? new VacancyTerms([], terms.Corrections) : null;
        Replace(job, job with { Check = null, Conditions = kept });
    }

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
