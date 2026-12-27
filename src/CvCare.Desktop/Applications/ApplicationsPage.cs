using CvCare.Application;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;

namespace CvCare.Desktop.Applications;

/// <summary>The jobs gone after, and the CV made for each: a list, and the one opened from it.</summary>
public sealed partial class ApplicationsPage(
    Workspace workspace, ToastState toasts, Action<JobApplication> edit, Action<Section> open) : SectionPage
{
    private readonly CvReview _review = new();
    private JobApplicationId? _openId;
    private JobApplicationId? _doomedId;

    protected override void Render()
    {
        using (Content("Applications - CV Care"))
        {
            if (Find(_openId) is { } application)
            {
                Details(application);
            }
            else
            {
                List();
            }
        }

        if (_leaving)
        {
            Confirm(
                "Discard unsaved details?",
                "Your last saved details will remain.",
                "Discard",
                LeaveCommand,
                StayCommand,
                kind: ButtonKind.Destructive);
        }
        else if (Find(_doomedId) is { } doomed)
        {
            Confirm(
                "Delete this application?",
                Format($"The CV made for {doomed.Brief.Title} goes with it. This can't be undone."),
                "Delete",
                DeleteCommand,
                CancelDeleteCommand,
                kind: ButtonKind.Destructive);
        }
    }

    private void Details(JobApplication application)
    {
        using (HeaderBar())
        {
            Button(Icons.Back, "Back", BackCommand);
            using (Column().Grow().MinWidth(TitleWidth).Gap(3))
            {
                Text(application.Brief.Title).AsTitle();
                if (application.Brief.Company.Length > 0)
                {
                    Text(application.Brief.Company).Muted().Wrap();
                }
            }

            using (Row(id: "actions").Gap(12).ItemsCenter().Bold())
            {
                Button(Icons.Copy, Below(Stacked) ? "Copy" : "Copy as Markdown", CopyCommand, label: "Copy as Markdown");
                Button(Symbols.Bin, AskDeleteCommand(application.Id.Value), label: "Delete").Tooltip("Delete");
                Button("Edit and export", EditCommand(application), ButtonKind.Primary).Bold();
            }
        }

        using (Row(id: "bar").PadX(12).PadTop(4).Gap(12).ItemsCenter().BorderBottom(1, Colors.Border))
        {
            using (Tabs(label: "Application").Grow())
            {
                Tab("CV", _part is Part.Cv, ShowCommand(Part.Cv), id: (int)Part.Cv);
                Tab("Details", _part is Part.Details, ShowCommand(Part.Details), id: (int)Part.Details);
                Tab("Advert", _part is Part.Advert, ShowCommand(Part.Advert), id: (int)Part.Advert);
            }

            Select(_status, Statuses, MovedCommand, label: "Status").Width(150);
        }

        using (TabPanel(id: (int)_part, label: "Application").Grow())
        {
            OpenPart(application);
        }
    }

    private JobApplication? Find(JobApplicationId? id) =>
        id is null ? null : workspace.Applications.FirstOrDefault(application => application.Id == id);

    [Command]
    private void New() => open(Section.Tailor);

    [Command]
    private void Copy()
    {
        if (Find(_openId) is { } application)
        {
            SetClipboard(application.Edition is { } draft ? Editions.Markdown(draft) : MarkdownCv.Render(application.Cv));
            toasts.Show("Copied", NoticeKind.Success);
        }
    }

    [Command]
    private void AskDelete(string id) => _doomedId = JobApplicationId.From(id);

    [Command]
    private void CancelDelete() => _doomedId = null;

    [Command]
    private void Delete()
    {
        if (_doomedId is { } id)
        {
            _doomedId = null;
            Changed = Changed && id != _openId;
            Store(workspace.DeleteAsync(id, CancellationToken.None));
        }
    }

    private async void Store(Task change)
    {
        try
        {
            await change;
            if (Find(_openId) is { } current)
            {
                Refresh(current);
            }
        }
        catch (StorageException problem)
        {
            toasts.Show(problem.Message, NoticeKind.Error);
        }
    }

    // What was stored may differ from what is typed: moving to Applied fills in the day, and typing goes on meanwhile.
    private void Refresh(JobApplication current)
    {
        _status.Selected = (int)current.Status;
        if (!Changed)
        {
            _date.Value = Written(current.AppliedOn);
        }

        Changed = current.Notes != _notes.Value
            || current.Brief.Title != _title.Value.Trim()
            || current.Brief.Company != _company.Value.Trim()
            || Written(current.AppliedOn) != _date.Value.Trim();
    }
}
