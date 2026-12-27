using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Desktop.Components;
using CvCare.Desktop.Profile;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Tailoring;

/// <summary>From an advert to a checked CV for it.</summary>
public sealed partial class TailorPage(
    Workspace workspace,
    DesktopServices services,
    ToastState toasts,
    ProfilePage profile,
    Action<JobApplication> edit,
    Action<Section> open,
    Action<Provider> configure) : SectionPage, IDisposable
{
    private readonly TextEditor _advert = new() { Multiline = true };
    private readonly CvReview _review = new(services.Paper, () => open(Section.Templates));
    private readonly Revision _revision = new(workspace);
    private CancellationTokenSource? _running;
    private TailoringStep _step;
    private JobPosting? _posting;
    private TailoredJob? _job;
    private JobApplication? _saved;
    private bool _reviewing;
    private bool _saving;
    private string? _error;

    protected override bool Wide => _running is null && _reviewing && _job is not null;

    public void Dispose()
    {
        _fetch?.Cancel();
        _running?.Cancel();
        _review.Dispose();
    }

    protected override void Render()
    {
        using (Content("Tailor a CV - CV Care"))
        {
            if (_running is null && _reviewing && _job is { } job)
            {
                Result(job);
            }
            else
            {
                Start();
            }
        }

        if (_starting)
        {
            Confirm("Start a new application?", "The current unsaved advert and edits will be discarded.",
                "Start new", ClearApplicationCommand, StayCommand, kind: ButtonKind.Destructive);
        }
        else if (_discarding)
        {
            Confirm("Discard unsaved evidence?", "Your saved profile and CV will stay as they are.",
                "Discard", DiscardCommand, StayCommand, kind: ButtonKind.Destructive);
        }
    }

    private void Result(TailoredJob job)
    {
        using (Header(job.Brief.Title, job.Brief.Company, back: LeaveCommand))
        {
            CopyButton(CopyCommand);
            if (_saved is { } saved)
            {
                Button("Edit and export", EditCommand(saved), ButtonKind.Primary).Bold().Disabled(Changed);
            }
            else
            {
                Button("Save application", TrackCommand, ButtonKind.Primary).Bold().Disabled(_saving || Changed);
            }
        }

        if (_error is not null)
        {
            Banner(NoticeKind.Error, _error);
        }

        Place(_review);
    }

    [Command]
    private async void Tailor()
    {
        if (_running is not null || _saving || _adding || Fetching || !_revision.Ready || !Ready)
        {
            return;
        }

        using CancellationTokenSource running = new();
        _running = running;
        _error = null;
        _step = TailoringStep.ReadingAdvert;
        JobPosting posting = new(_advert.Value);
        try
        {
            // The steps come from whichever thread the work is on; Post brings them to this one.
            Connection connection = _revision.Connection;
            if (!await SaveEvidenceAsync(running.Token))
            {
                return;
            }

            var saved = workspace.Profile;
            TailoringOptions options = _revision.Writing.Options with { Highlights = _revision.Highlights };
            TailoringResult result = connection.Provider == Provider.Offline
                ? await Task.Run(() => OfflineTailor.Tailor(saved, posting, running.Token), running.Token)
                : await new CvTailor(services.Providers.Connect(connection), options).TailorAsync(
                    saved, posting, step => Post(StepCommand(step)), running.Token);
            running.Token.ThrowIfCancellationRequested();
            Show(posting, result);
        }
        catch (StorageException problem)
        {
            _error = problem.Message;
        }
        catch (OperationCanceledException)
        {
            // The user pressed Stop: whatever was on the page before stays.
        }
        finally
        {
            _running = null;
        }
    }

    private void Show(JobPosting posting, TailoringResult result)
    {
        switch (result)
        {
            case TailoredJob job:
                job = WithDetails(job);
                (_posting, _job, _saved, _reviewing) = (posting, job, null, true);
                _review.Changes = _revision;
                _review.RunAgain = Tailor;
                _review.Show(job.Cv, SelectedTemplate);
                break;
            case AiFailure failure:
                _error = failure.Message;
                break;
        }
    }

    [Command]
    private void Step(TailoringStep step) => _step = step;

    [Command]
    private void Stop() => _running?.Cancel();

    [Command]
    private void Review() => _reviewing = true;

    [Command]
    private void Copy() => Copy(Editions.Markdown(Editions.Create(_job!.Cv, _review.Layout)));

    [Command]
    private void Edit(JobApplication saved) => edit(saved);

    [Command]
    private async void Track()
    {
        if (_job is not { } job || _posting is not { } posting || _saving || Changed)
        {
            return;
        }

        _saving = true;
        _revision.Busy = true;
        try
        {
            JobApplication saved = await workspace.TrackAsync(posting, job, _review.Layout, CancellationToken.None);
            if (job == _job)
            {
                _saved = saved;
            }

            toasts.Show("Saved to your applications", NoticeKind.Success);
        }
        catch (StorageException problem)
        {
            toasts.Show(problem.Message, NoticeKind.Error);
        }
        finally
        {
            _saving = false;
            _revision.Busy = false;
        }
    }
}
