using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Desktop.Profile;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Tailoring;

/// <summary>From a pasted advert to a CV for it.</summary>
public sealed partial class TailorPage(
    Workspace workspace,
    DesktopServices services,
    ToastState toasts,
    ProfilePage profile,
    Action<JobApplication> edit,
    Action<Section> open) : SectionPage
{
    private readonly TextEditor _advert = new() { Multiline = true };
    private readonly CvReview _review = new();
    private CancellationTokenSource? _running;
    private TailoringStep _step;
    private JobPosting? _posting;
    private TailoredJob? _job;
    private JobApplication? _saved;
    private bool _reviewing;
    private bool _tracked;
    private string? _error;

    protected override void Render()
    {
        using (Content("Tailor a CV - CV Care"))
        {
            if (_reviewing && _job is { } job)
            {
                Result(job);
            }
            else
            {
                Start();
            }
        }
    }

    private void Result(TailoredJob job)
    {
        using (HeaderBar())
        {
            Button(Icons.Back, "Advert", LeaveCommand);
            using (Column().Grow().MinWidth(TitleWidth).Gap(3))
            {
                Text(job.Brief.Title).AsTitle();
                if (job.Brief.Company.Length > 0)
                {
                    Text(job.Brief.Company).Muted().Wrap();
                }
            }

            using (Row(id: "actions").Gap(12).ItemsCenter().Bold())
            {
                Button(Icons.Copy, Below(Stacked) ? "Copy" : "Copy as Markdown", CopyCommand, label: "Copy as Markdown");
                Button(
                    _tracked ? "Saved" : "Save application",
                    TrackCommand,
                    _tracked ? ButtonKind.Standard : ButtonKind.Primary).Bold().Disabled(_tracked);
                if (_saved is { } saved)
                {
                    Button("Edit and export", EditCommand(saved), ButtonKind.Primary).Bold();
                }
            }
        }

        Place(_review);
    }

    [Command]
    private async void Tailor()
    {
        using CancellationTokenSource running = new();
        _running = running;
        _error = null;
        JobPosting posting = new(_advert.Value);
        try
        {
            // The steps come from whichever thread the work is on; Post brings them to this one.
            Connection connection = workspace.Preferences.Connection;
            var saved = workspace.Profile;
            Show(posting, connection.Provider == Provider.Offline
                ? await Task.Run(() => OfflineTailor.Tailor(saved, posting, running.Token), running.Token)
                : await new CvTailor(services.Providers.Connect(connection)).TailorAsync(
                    saved, posting, step => Post(StepCommand(step)), running.Token));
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
                _saved = null;
                (_posting, _job, _tracked, _reviewing) = (posting, job, false, true);
                _review.Show(job.Cv);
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
    private void Leave() => _reviewing = false;

    [Command]
    private void Review() => _reviewing = true;

    [Command]
    private void Copy()
    {
        if (_job is { } job)
        {
            SetClipboard(MarkdownCv.Render(job.Cv));
            toasts.Show("Copied", NoticeKind.Success);
        }
    }

    [Command]
    private void Edit(JobApplication saved) => edit(saved);

    [Command]
    private async void Track()
    {
        if (_job is not { } job || _posting is not { } posting || _tracked)
        {
            return;
        }

        _tracked = true;
        try
        {
            var saved = await workspace.TrackAsync(posting, job, CancellationToken.None);
            if (job == _job)
            {
                _saved = saved;
            }

            toasts.Show("Saved to your applications", NoticeKind.Success);
        }
        catch (StorageException problem)
        {
            _tracked = false;
            toasts.Show(problem.Message, NoticeKind.Error);
        }
    }
}
