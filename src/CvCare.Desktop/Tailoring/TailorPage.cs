using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Desktop.Components;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Tailoring;

/// <summary>From a pasted advert to a CV for it.</summary>
public sealed partial class TailorPage(Workspace workspace, CvTailor tailor, ToastState toasts) : Page
{
    private readonly TextEditor _advert = new() { Multiline = true };
    private readonly CvPreview _preview = new();
    private readonly MatchReport _report = new();
    private CancellationTokenSource? _running;
    private TailoringStep _step;
    private JobPosting? _posting;
    private TailoredJob? _job;
    private bool _tracked;
    private string? _error;

    protected override void Render()
    {
        using (Content("Tailor a CV").Pad(24).Gap(16))
        {
            Text("Tailor a CV").Title();
            using (Column(id: "tailor").Grow().Gap(16).ScrollY().Scrollbars(gutter: true))
            {
                Advert();
                if (_error is not null)
                {
                    Banner(NoticeKind.Error, _error);
                }

                if (_job is { } job)
                {
                    Result(job);
                }
            }
        }
    }

    private void Advert()
    {
        using (Card(Axis.Column).AsPanel())
        {
            using (Field("Job advert", null, "Paste all of it. It is sent to Anthropic with your profile.").FillWidth())
            {
                TextField(_advert).Height(180);
            }

            using (Row().Gap(12).ItemsCenter())
            {
                if (_running is null)
                {
                    bool ready = workspace.Profile.HasEvidence && _advert.Value.Length > 0;
                    Button("Tailor my CV", TailorCommand, ButtonKind.Primary).Disabled(!ready);
                }
                else
                {
                    Button("Stop", StopCommand);
                    Spinner(label: Describe(_step));
                    Text(Describe(_step)).Muted();
                }
            }

            if (!workspace.Profile.HasEvidence)
            {
                Text("First save a role in your profile, with something you did in it.").Muted().Wrap();
            }
        }
    }

    private void Result(TailoredJob job)
    {
        using (Row().Gap(12).ItemsCenter())
        {
            Text(job.Brief.Title).Heading().Grow().Wrap();
            Button("Copy as Markdown", CopyCommand);
            Button(_tracked ? "Saved" : "Save application", TrackCommand, ButtonKind.Primary).Disabled(_tracked);
        }

        foreach (string note in job.Cv.Notes)
        {
            Banner(NoticeKind.Warning, note).Id(note);
        }

        Place(_report);
        Place(_preview);
    }

    private static string Describe(TailoringStep step) => step switch
    {
        TailoringStep.ReadingAdvert => "Reading the advert",
        TailoringStep.MatchingEvidence => "Finding your evidence",
        _ => "Writing, and checking every line",
    };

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
            Show(posting, await tailor.TailorAsync(
                workspace.Profile, posting, step => Post(StepCommand(step)), running.Token));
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
                (_posting, _job, _tracked) = (posting, job, false);
                (_preview.Cv, _report.Cv) = (job.Cv, job.Cv);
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
    private void Copy()
    {
        if (_job is { } job)
        {
            SetClipboard(MarkdownCv.Render(job.Cv));
            toasts.Show("Copied", NoticeKind.Success);
        }
    }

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
            await workspace.TrackAsync(posting, job, CancellationToken.None);
            toasts.Show("Saved to your applications", NoticeKind.Success);
        }
        catch (StorageException problem)
        {
            _tracked = false;
            toasts.Show(problem.Message, NoticeKind.Error);
        }
    }
}
