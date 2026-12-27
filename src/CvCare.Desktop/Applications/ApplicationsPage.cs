using CvCare.Application;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Desktop.Components;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;

namespace CvCare.Desktop.Applications;

/// <summary>The jobs gone after, and the CV made for each: a list, and the one opened from it.</summary>
public sealed partial class ApplicationsPage(
    Workspace workspace, ToastState toasts, Action<JobApplication> edit, Action<Section> open,
    Action<JobApplication, string?> revise, Action start, IPaper paper) : SectionPage
{
    private readonly CvReview _review = new(paper);
    private JobApplicationId? _openId;
    private JobApplicationId? _doomedId;

    protected override bool Wide => Find(_openId) is not null;

    protected override void Render()
    {
        using (Content("Applications - CV Care"))
        {
            if (Find(_openId) is { } application)
            {
                Job(application);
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

    private JobApplication? Find(JobApplicationId? id) =>
        id is null ? null : workspace.Applications.FirstOrDefault(application => application.Id == id);

    private void Revise(string? requirement)
    {
        if (Find(_openId) is { } application)
        {
            revise(application, requirement);
            open(Section.Tailor);
        }
    }

    [Command]
    private void New()
    {
        open(Section.Tailor);
        start();
    }

    [Command]
    private void Copy()
    {
        if (Find(_openId) is { } application)
        {
            Copy(Editions.Markdown(application.Edition ?? Editions.Create(application.Cv, _review.Layout)));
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
            if (id == _openId)
            {
                Details.Discard();
            }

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
                _status.Selected = (int)current.Status;
                Details.Refresh(current);
            }
        }
        catch (StorageException problem)
        {
            toasts.Show(problem.Message, NoticeKind.Error);
        }
    }
}
