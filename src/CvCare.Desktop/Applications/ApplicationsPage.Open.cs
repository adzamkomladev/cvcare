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
    private readonly JobAdvert _advert = new(toasts);
    private bool _leaving;

    /// <summary>Whether there are details typed and not saved.</summary>
    public bool Changed => Find(_openId) is not null && (Details.Changed || Tracking.Changed || _practice?.Changed == true);

    private JobDetails Details => field ??= new(toasts, Save);

    /// <summary>Opens an application from elsewhere, once any unsaved details are dealt with.</summary>
    public void Visit(ApplicationSummary application)
    {
        _leaving = Changed;
        if (_leaving)
        {
            _pendingVisit = application.Id;
        }
        else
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

        Tracking.Refresh(application);
        _advert.Posting = application.Posting;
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
    private void Open(string id) => OpenAt(id, progress: false);

    private async void OpenAt(string id, bool progress, bool practice = false)
    {
        EndPractice();
        JobApplicationId key = JobApplicationId.From(id);
        _showSent = _removingRecord = false;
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
            Details.Show(application);
            Tracking.Show(application);
            _review.Tracking = Tracking;
            (_review.Revise, _review.Advert, _review.Details) = (Revise, _advert, Details);
            _review.Show(application.Cv, application.Layout ?? TemplateCatalog.Default(workspace.Preferences));
            if (progress)
            {
                _review.ShowProgress();
            }

            if (practice)
            {
                Prepare();
            }
        }
    }

    [Command]
    private void Back()
    {
        _pendingVisit = null;
        _leaving = Changed;
        if (!_leaving)
        {
            _openId = null;
        }
    }

    [Command]
    private void Leave()
    {
        EndPractice();
        Details.Discard();
        (_leaving, _openId) = (false, null);
        if (_pendingVisit is { } pending)
        {
            _pendingVisit = null;
            Open(pending.Value);
        }
    }

    [Command]
    private void Stay() => (_leaving, _pendingVisit) = (false, null);

    [Command]
    private void Edit(JobApplication application) => edit(application);

    [Command]
    private void Moved()
    {
        if (_openId is { } id)
        {
            ApplicationStatus status = (ApplicationStatus)_status.Selected;
            Store(workspace.MoveAsync(id, status, CancellationToken.None));
            if (status == ApplicationStatus.Applied)
            {
                _review.ShowProgress();
            }
        }
    }
}
