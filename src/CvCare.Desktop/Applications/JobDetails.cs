using System.Globalization;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Applications;

/// <summary>What the user notes about an application, kept as typed until it is saved.</summary>
internal sealed partial class JobDetails(ToastState toasts, Action<Func<JobApplication, JobApplication>> save) : View
{
    private const string DateFormat = "yyyy-MM-dd";

    private readonly TextEditor _notes = new() { Multiline = true };
    private readonly TextEditor _url = new();
    private readonly TextEditor _date = new();
    private readonly TextEditor _title = new();
    private readonly TextEditor _company = new();

    /// <summary>Whether there are details typed and not saved.</summary>
    public bool Changed { get; private set; }

    public void Show(JobApplication application)
    {
        _notes.Value = application.Notes;
        _date.Value = Written(application.AppliedOn);
        _url.Value = application.Posting.Source?.Url ?? "";
        _title.Value = application.Brief.Title;
        _company.Value = application.Brief.Company;
        Changed = false;
    }

    /// <summary>Takes in what was stored, which may differ from what is typed: moving to Applied fills in the day, and
    /// typing goes on meanwhile.</summary>
    public void Refresh(JobApplication current)
    {
        if (!Changed)
        {
            _date.Value = Written(current.AppliedOn);
        }

        Changed = current.Notes != _notes.Value
            || current.Brief.Title != _title.Value.Trim()
            || current.Brief.Company != _company.Value.Trim()
            || (current.Posting.Source?.Url ?? "") != _url.Value.Trim()
            || Written(current.AppliedOn) != _date.Value.Trim();
    }

    /// <summary>Lets go of what was typed.</summary>
    public void Discard() => Changed = false;

    protected override void Render()
    {
        Text("For you alone. None of this goes in your CV.").Small().Muted().Wrap();
        using (Field("Role").FillWidth())
        {
            TextField(_title).MinHeight(36).OnChange(EditedCommand);
        }

        using (Field("Company").FillWidth())
        {
            TextField(_company).MinHeight(36).OnChange(EditedCommand);
        }

        using (Field("Applied on", null, "Like 2026-04-23, or leave it empty").FillWidth())
        {
            TextField(_date).MinHeight(36).OnChange(EditedCommand);
        }

        using (Field("Vacancy link", null, "Use the public HTTPS link or leave empty to unlink.").FillWidth())
        {
            TextField(_url).MinHeight(36).OnChange(EditedCommand);
        }

        using (Field("Application notes").FillWidth())
        {
            TextField(_notes).Height(140).OnChange(EditedCommand);
        }

        Button("Save details", SaveCommand).AlignSelf(Align.Start)
            .Disabled(!Changed || string.IsNullOrWhiteSpace(_title.Value));
    }

    private static string Written(DateOnly? date) => date?.ToString(DateFormat, CultureInfo.InvariantCulture) ?? "";

    [Command]
    private void Edited() => Changed = true;

    [Command]
    private void Save()
    {
        DateOnly? date = null;
        if (!string.IsNullOrWhiteSpace(_date.Value))
        {
            if (!DateOnly.TryParseExact(
                _date.Value.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly applied))
            {
                toasts.Show("Use a date like 2026-04-23", NoticeKind.Warning);
                return;
            }

            date = applied;
        }

        string url = _url.Value.Trim();
        if (url.Length > 0 && Opportunity.Link(url) is null)
        {
            toasts.Show("Use a public HTTPS vacancy link or clear the link.", NoticeKind.Warning);
            return;
        }

        (string notes, string title, string company) = (_notes.Value, _title.Value.Trim(), _company.Value.Trim());
        save(job => job with
        {
            Notes = notes,
            AppliedOn = date,
            Brief = job.Brief with { Title = title, Company = company },
            Posting = job.Posting with { Source = VacancyLink.From(url, job.Posting.Source) },
        });
    }
}
