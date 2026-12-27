using CvCare.Application;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Desktop.Components;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;

namespace CvCare.Desktop.Applications;

/// <summary>The jobs gone after, and the CV made for each.</summary>
public sealed partial class ApplicationsPage(Workspace workspace, ToastState toasts) : Page
{
    private readonly CvPreview _preview = new();
    private JobApplicationId? _openId;
    private bool _confirmingDelete;

    private JobApplication? OpenApplication =>
        workspace.Applications.FirstOrDefault(application => application.Id == _openId);

    protected override void Render()
    {
        using (Content("Applications").Pad(24).Gap(16))
        {
            Text("Applications").Title();
            foreach (string problem in workspace.ApplicationProblems)
            {
                Banner(NoticeKind.Warning, problem).Id(problem);
            }

            if (workspace.Applications.Count == 0)
            {
                Text("Nothing here yet. Tailor a CV to a job, then save it to keep track of it.").Muted().Wrap();
                return;
            }

            using (Column(id: "applications").Grow().Gap(16).ScrollY().Scrollbars(gutter: true))
            {
                List();
                if (OpenApplication is { } application)
                {
                    Details(application);
                }
            }
        }

        if (_confirmingDelete && OpenApplication is { } doomed)
        {
            Confirm(
                "Delete this application?",
                Format($"The CV made for {doomed.Brief.Title} goes with it. This can't be undone."),
                "Delete",
                DeleteCommand,
                CancelDeleteCommand);
        }
    }

    private void List()
    {
        using (ListBox(label: "Applications").FillWidth())
        {
            foreach (JobApplication application in workspace.Applications)
            {
                string id = application.Id.Value;
                using (ListItem(application.Id == _openId, OpenCommand(id), id: id).Gap(12).ItemsCenter())
                {
                    using (Column().Grow().Gap(2))
                    {
                        Text(application.Brief.Title).Bold().Wrap();
                        Text(application.Brief.Company).Small().Muted().Wrap();
                    }

                    Badge(application.Status.ToString(), KindOf(application.Status));
                }
            }
        }
    }

    private void Details(JobApplication application)
    {
        using (Segmented(label: "Status").WrapItems())
        {
            foreach (ApplicationStatus status in Enum.GetValues<ApplicationStatus>())
            {
                Segment(status.ToString(), application.Status == status, MoveCommand(status), id: (int)status);
            }
        }

        using (Row().Gap(12))
        {
            Button("Copy as Markdown", CopyCommand);
            Button("Delete", AskDeleteCommand, ButtonKind.Destructive);
        }

        _preview.Cv = application.Cv;
        Place(_preview);
    }

    private static NoticeKind KindOf(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Offer => NoticeKind.Success,
        ApplicationStatus.Interviewing => NoticeKind.Info,
        ApplicationStatus.Rejected => NoticeKind.Error,
        _ => NoticeKind.Neutral,
    };

    [Command]
    private void Open(string id) => _openId = JobApplicationId.From(id);

    [Command]
    private void Copy()
    {
        if (OpenApplication is { } application)
        {
            SetClipboard(MarkdownCv.Render(application.Cv));
            toasts.Show("Copied", NoticeKind.Success);
        }
    }

    [Command]
    private void Move(ApplicationStatus status) =>
        Store(id => workspace.MoveAsync(id, status, CancellationToken.None));

    [Command]
    private void AskDelete() => _confirmingDelete = true;

    [Command]
    private void CancelDelete() => _confirmingDelete = false;

    [Command]
    private void Delete()
    {
        _confirmingDelete = false;
        Store(id => workspace.DeleteAsync(id, CancellationToken.None));
    }

    private async void Store(Func<JobApplicationId, Task> change)
    {
        if (_openId is not { } id)
        {
            return;
        }

        try
        {
            await change(id);
        }
        catch (StorageException problem)
        {
            toasts.Show(problem.Message, NoticeKind.Error);
        }
    }
}
