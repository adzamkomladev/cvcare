using System.Globalization;
using CvCare.Desktop.Look;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;

namespace CvCare.Desktop.Applications;

/// <summary>The part of the page about one application: its CV, what the user notes about it, and the advert.</summary>
public sealed partial class ApplicationsPage
{
    private const string DateFormat = "yyyy-MM-dd";
    private static readonly SelectOption[] Statuses = [.. Enum.GetNames<ApplicationStatus>()];

    private readonly SelectState _status = new();
    private readonly TextEditor _notes = new() { Multiline = true };
    private readonly TextEditor _date = new();
    private readonly TextEditor _title = new();
    private readonly TextEditor _company = new();
    private Part _part = Part.Cv;
    private bool _leaving;

    private enum Part
    {
        Cv,
        Details,
        Advert,
    }

    /// <summary>Whether there are details typed and not saved.</summary>
    public bool Changed { get; private set; }

    private void OpenPart(JobApplication application)
    {
        switch (_part)
        {
            case Part.Cv:
                if (application.Edition is not null)
                {
                    using (Row(id: "edited").Pad(12).BorderBottom(1, Colors.Border))
                    {
                        Banner(NoticeKind.Info, "This is the CV as it was tailored. Edit and export has your edited one.");
                    }
                }

                Place(_review);
                break;
            case Part.Details:
                using (Body("details"))
                {
                    Details();
                }

                break;
            default:
                using (Body("advert"))
                {
                    using (Panel("The advert", "As it was when you tailored this CV.", Symbols.Briefcase))
                    {
                        Text(application.Posting.Text).Wrap().LineHeight(1.5f);
                    }
                }

                break;
        }
    }

    private void Details()
    {
        using (Panel("Details", "For you alone. None of this goes in your CV.", Symbols.Sheet))
        {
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

            using (Field("Application notes").FillWidth())
            {
                TextField(_notes).Height(140).OnChange(EditedCommand);
            }

            using (Row())
            {
                Button("Save details", SaveDetailsCommand).Disabled(!Changed || string.IsNullOrWhiteSpace(_title.Value));
            }
        }
    }

    private void Fill(JobApplication application)
    {
        _status.Selected = (int)application.Status;
        _notes.Value = application.Notes;
        _date.Value = Written(application.AppliedOn);
        _title.Value = application.Brief.Title;
        _company.Value = application.Brief.Company;
        Changed = false;
    }

    private static string Written(DateOnly? date) => date?.ToString(DateFormat, CultureInfo.InvariantCulture) ?? "";

    [Command]
    private void Open(string id)
    {
        _openId = JobApplicationId.From(id);
        _part = Part.Cv;
        if (Find(_openId) is { } application)
        {
            _review.Show(application.Cv);
            Fill(application);
        }
    }

    [Command]
    private void Back()
    {
        _leaving = Changed;
        if (!_leaving)
        {
            _openId = null;
        }
    }

    [Command]
    private void Leave()
    {
        (_leaving, Changed) = (false, false);
        _openId = null;
    }

    [Command]
    private void Stay() => _leaving = false;

    [Command]
    private void Show(Part part) => _part = part;

    [Command]
    private void Edited() => Changed = true;

    [Command]
    private void Edit(JobApplication application) => edit(application);

    [Command]
    private void Moved()
    {
        if (_openId is { } id)
        {
            Store(workspace.MoveAsync(id, (ApplicationStatus)_status.Selected, CancellationToken.None));
        }
    }

    [Command]
    private void SaveDetails()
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

        if (_openId is { } id)
        {
            (string notes, string title, string company) = (_notes.Value, _title.Value.Trim(), _company.Value.Trim());
            Store(workspace.ChangeAsync(
                id,
                job => job with { Notes = notes, AppliedOn = date, Brief = job.Brief with { Title = title, Company = company } },
                CancellationToken.None));
        }
    }
}
