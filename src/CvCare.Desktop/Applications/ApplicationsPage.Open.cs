using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Desktop.Look;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;

namespace CvCare.Desktop.Applications;

/// <summary>The part of the page about one application: its CV, and beside it how it answers the job, the advert and
/// what the user notes.</summary>
public sealed partial class ApplicationsPage
{
    private const float StatusWidth = 130;
    private static readonly SelectOption[] Statuses = [.. Enum.GetNames<ApplicationStatus>()];

    private readonly SelectState _status = new();
    private readonly JobAdvert _advert = new();
    private bool _leaving;

    /// <summary>Whether there are details typed and not saved.</summary>
    public bool Changed => Details.Changed;

    private JobDetails Details => field ??= new(toasts, Save);

    /// <summary>Opens an application from elsewhere, once any unsaved details are dealt with.</summary>
    public void Visit(ApplicationSummary application)
    {
        _leaving = Changed;
        if (!_leaving)
        {
            Open(application.Id.Value);
        }
    }

    private void Job(JobApplication application)
    {
        using (Header(application.Brief.Title, application.Brief.Company, back: BackCommand))
        {
            Button(Symbols.Bin, AskDeleteCommand(application.Id.Value), ButtonKind.Ghost, label: "Delete").Tooltip("Delete");
            Select(_status, Statuses, MovedCommand, label: "Status").Width(StatusWidth);
            CopyButton(CopyCommand);
            Button("Edit and export", EditCommand(application), ButtonKind.Primary).Bold();
        }

        _review.Note = application.Edition is null ? null : "This is the checked CV. Open Edit and export for your saved draft.";
        Place(_review);
    }

    private void Save(Func<JobApplication, JobApplication> change)
    {
        if (_openId is { } id)
        {
            Store(workspace.ChangeAsync(id, change, CancellationToken.None));
        }
    }

    [Command]
    private async void Open(string id)
    {
        JobApplicationId key = JobApplicationId.From(id);
        _openId = key;
        try
        {
            await workspace.OpenAsync(key, CancellationToken.None);
        }
        catch (StorageException problem)
        {
            toasts.Show(problem.Message, NoticeKind.Error);
            return;
        }

        if (_openId == key && Find(key) is { } application)
        {
            _status.Selected = (int)application.Status;
            _advert.Words = application.Posting.Text;
            Details.Show(application);
            (_review.Revise, _review.Advert, _review.Details) = (Revise, _advert, Details);
            _review.Show(application.Cv, application.Layout ?? TemplateCatalog.Default(workspace.Preferences));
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
        Details.Discard();
        (_leaving, _openId) = (false, null);
    }

    [Command]
    private void Stay() => _leaving = false;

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
}
