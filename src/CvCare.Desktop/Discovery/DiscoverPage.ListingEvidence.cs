using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private readonly SelectState _correction = new();
    private readonly SelectState _known = new();
    private readonly TextEditor _actual = new();

    private void EvidenceDetails(Listing row)
    {
        var job = row.Assessment.Job;
        var members = row.Kept ? Kept.Sources(job) : [job];
        foreach (var member in members)
        {
            if (member.Conditions is not { } terms)
            {
                continue;
            }
            using (Column(id: member.Url).Gap(8))
            {
                Rule();
                string type = terms.EmployerSite ? "Employer" : "Source";
                Text($"{type} · {Opportunity.Link(member.Url)!.IdnHost}").Bold().Wrap();
                foreach (var (index, detail) in terms.Corrections.Concat(terms.Evidence)
                    .Where(d => d.Source == DetailSource.Confirmed || d.Field is not (JobField.Role or JobField.Seniority)
                        && !row.Assessment.Conditions.Any(c => c.Proof == d)).DistinctBy(d => (d.Field, d.Value, d.Source)).Index())
                {
                    using (Row(id: index).Gap(10).WrapItems())
                    {
                        string label = detail.Source == DetailSource.Confirmed ? "Your correction" : detail.Source.ToString();
                        Text($"{PreferenceRule.Label(detail.Field)} · {label}").Small().Muted().Width(195).Wrap();
                        Text(detail.Quote).Small().Grow().Wrap();
                        if (detail.Source == DetailSource.Confirmed)
                        {
                            Button("Reset", ResetCorrectionCommand(detail.Field), ButtonKind.Link)
                                .Disabled(Busy || member != job);
                        }
                    }
                }
            }
        }
        if (!row.Kept)
        {
            return;
        }

        Button(_correcting ? "Cancel correction" : "Correct details", CorrectCommand, ButtonKind.Link)
            .Disabled(Busy).AlignSelf(Align.Start);
        if (!_correcting)
        {
            return;
        }

        Text("Your correction takes priority for this source until you reset it.").Small().Muted().Wrap();
        Checkbox("I checked the employer’s site", job.Conditions?.EmployerSite == true, EmployerSiteCommand(job)).Disabled(Busy);
        JobField field = (JobField)_correction.Selected;
        using (Row().Gap(10).WrapItems().ItemsCenter())
        {
            Select(_correction, Fields, CorrectionTypeCommand, label: "Detail to correct").Width(184).MinHeight(38);
            if (Choices(field) is { } choices)
            {
                Select(_known, choices, TimingCommand, label: "Confirmed value").Width(160).MinHeight(38);
            }
            else
            {
                TextField(_actual, Hint(field), label: "Confirmed value").MinWidth(175).Grow().MinHeight(38);
            }
            Button("Confirm detail", ConfirmDetailCommand(job), ButtonKind.Primary).Disabled(Busy);
        }
    }

    [Command]
    private void Correct()
    {
        _correcting = !_correcting;
        CorrectionType();
    }

    [Command]
    private void CorrectionType()
    {
        _actual.Value = "";
        _known.Selected = 0;
    }

    [Command]
    private void EmployerSite(Opportunity job)
    {
        var terms = job.Conditions ?? new VacancyTerms([], []);
        Replace(job, job with { Conditions = terms with { EmployerSite = !terms.EmployerSite } });
    }

    [Command]
    private void ConfirmDetail(Opportunity job)
    {
        JobField field = (JobField)_correction.Selected;
        string value = Choices(field) is null ? _actual.Value.Trim() : field == JobField.Workplace
            ? _known.Selected switch { 0 => "Remote", 1 => "Hybrid", _ => "On-site" } : _known.Selected == 0 ? "Yes" : "No";
        if (value.Length is 0 or > 240 || value.Any(char.IsControl)
            || PreferenceRule.Monetary(field) && SalaryRange.Parse(value) is null)
        {
            _problem = "Enter a clear value of up to 240 characters. For pay include a currency and amount.";
            return;
        }

        var terms = job.Conditions ?? new VacancyTerms([], []);
        Replace(job, job with { Conditions = terms.Correct(field, value) });
        _correcting = false;
        _hideConflicts = false;
    }

    [Command]
    private void ResetCorrection(JobField field)
    {
        if (workspace.Preferences.SavedJobs.FirstOrDefault(j => j.Identity == _assessing) is { Conditions: { } terms } job)
        {
            Replace(job, job with { Conditions = terms.Correct(field, "") });
        }
    }
}
