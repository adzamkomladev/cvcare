using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Desktop.Components;
using CvCare.Desktop.Profile;
using CvCare.Domain.Applications;

namespace CvCare.Desktop.Tailoring;

/// <summary>From adverts to checked CVs for them. Each CV is a run of its own, so that one can be reviewed while others
/// are being made.</summary>
public sealed partial class TailorPage(
    Workspace workspace,
    DesktopServices services,
    ToastState toasts,
    ProfilePage profile,
    Action<JobApplication> edit,
    Action<Section> open,
    Action<Provider> configure) : SectionPage, IDisposable
{
    private readonly CvReview _review = new(services.Paper, () => open(Section.Templates));
    private readonly ModelChoice _ai = new(workspace, configure, services.Providers.ClaudeGateway);
    private TailorRun? _open;
    private TailorRun? _doomed;
    private bool _clearing;

    /// <summary>Whether the page is the one on screen. A CV that is done while it isn't says so.</summary>
    public bool Showing { get; set; }

    /// <summary>Whether closing the window would lose something.</summary>
    public bool Changed => _runs.Exists(Unsaved);

    protected override bool Wide => _open is { Busy: false, Job: not null };

    public void Dispose()
    {
        _fetch?.Cancel();
        foreach (TailorRun run in _runs)
        {
            run.Queued = false;
            run.Work?.Cancel();
        }
    }

    protected override void Render()
    {
        using (Content("Tailor a CV - CV Care").OnFileDrop(DropPicturesCommand))
        {
            switch (_open)
            {
                case { Busy: true } run:
                    Working(run);
                    break;
                case { Job: { } job } run:
                    Result(run, job);
                    break;
                case { } run:
                    Stopped(run);
                    break;
                default:
                    Start();
                    break;
            }
        }

        if (_doomed is { } doomed)
        {
            Confirm("Remove this CV?", doomed.Busy ? "It is still being tailored." : "It hasn't been saved to your applications.",
                "Remove", RemoveCommand(doomed), StayCommand, kind: ButtonKind.Destructive);
        }
        else if (_clearing)
        {
            Confirm("Clear this form?", "The advert and details you entered will be removed.",
                "Clear", ClearFormCommand, StayCommand, kind: ButtonKind.Destructive);
        }
    }

    private void Result(TailorRun run, TailoredJob job)
    {
        using (Header(run.Name, run.Place, back: BackCommand))
        {
            CopyButton(CopyCommand(job));

            // One thing to do next: tailor again once something was added, or else keep the CV.
            ButtonKind kind = run.Additions > 0 || run.Typing ? ButtonKind.Standard : ButtonKind.Primary;
            if (SavedOf(run) is { } saved)
            {
                Button("Edit and export", EditCommand(saved), kind).Bold();
            }
            else
            {
                Button("Save application", TrackCommand(run), kind).Bold().Disabled(run.Saving);
            }
        }

        if (run.Problem is { } problem)
        {
            using (Centred(Row(id: "problem")).PadBottom(12))
            {
                Banner(NoticeKind.Error, problem).Grow();
            }
        }

        Place(_review);
    }

    // It failed or was stopped before there was a CV. The details can be changed, or tried as they are.
    private void Stopped(TailorRun run)
    {
        using (Header(run.Name, run.Place, back: BackCommand))
        {
        }

        using (Body("stopped"))
        using (Sheet("stopped-sheet"))
        {
            Heading(run.Problem is null ? "Stopped before it was done" : "This CV couldn't be made",
                run.Problem ?? "Nothing was kept from this try.");
            Place(run.Ai);
            using (Row().Gap(8).WrapItems())
            {
                Button("Try again", MakeCommand(run), ButtonKind.Primary).Bold().Disabled(!run.Ai.Connection.Valid);
                Button("Edit job details", ReuseCommand(run));
            }
        }
    }

    private JobApplication? SavedOf(TailorRun run) => workspace.History.Find(run.SavedAs);

    // Whether letting go of it loses something.
    private bool Unsaved(TailorRun run) => run.Busy || run.Typing || (run.Job is not null && SavedOf(run) is null);

    [Command]
    private void Back() => _open = null;

    [Command]
    private void Stay() => (_doomed, _clearing) = (null, false);

    [Command]
    private void Copy(TailoredJob job) => Copy(Editions.Markdown(Editions.Create(job.Cv, _review.Layout)));

    [Command]
    private void Edit(JobApplication saved) => edit(saved);

    [Command]
    private async void Track(TailorRun run)
    {
        if (run is not { Job: { } job, Saving: false, Busy: false })
        {
            return;
        }

        run.Saving = true;
        try
        {
            run.SavedAs = (await workspace.TrackAsync(run.Posting, job, run.Template, CancellationToken.None)).Id;
            toasts.Show("Saved to your applications", NoticeKind.Success);
        }
        catch (StorageException problem)
        {
            toasts.Show(problem.Message, NoticeKind.Error);
        }
        finally
        {
            run.Saving = false;
        }
    }
}
