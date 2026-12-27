using CvCare.Domain.Applications;

namespace CvCare.Desktop;

/// <summary>What stands between the user and losing an edit: moving to another draft, and closing the window.</summary>
public sealed partial class CvCareApp
{
    private bool _closing;
    private bool _confirmed;
    private bool _switching;
    private JobApplication? _next;
    private JobApplication? _editing;
    private bool _initialized;

    public override bool OnCloseRequested(UiContext ui, CloseReason reason)
    {
        _closing = !_confirmed && (_profile.Changed || _studio.Changed || _applications.Changed || _tailor.Changed);
        return !_closing;
    }

    public override void OnClosed(UiContext ui) => Dispose();

    private void Questions()
    {
        if (_closing)
        {
            Confirm(
                "Close without saving?",
                "Unsaved edits will be lost.",
                "Discard and close",
                ExitCommand,
                StayCommand,
                kind: ButtonKind.Destructive);
        }
        else if (_switching)
        {
            Confirm(
                "Discard draft edits?",
                "Save your draft first to keep these changes.",
                "Discard",
                SwitchCommand,
                StayCommand,
                kind: ButtonKind.Destructive);
        }
    }

    private void OpenDesigner()
    {
        if (!_initialized)
        {
            Edit(null);
        }
        else
        {
            Go(Section.Studio);
        }

        _studio.OpenDesigner();
    }

    private void Edit(JobApplication? job)
    {
        if (_initialized && job?.Id == _editing?.Id && (_studio.Changed || job is not null))
        {
            Go(Section.Studio);
            return;
        }

        _next = job;
        _switching = _studio.Changed;
        if (!_switching)
        {
            Switch();
        }
    }

    [Command]
    private void Switch()
    {
        _switching = false;
        _initialized = true;
        _editing = _next;
        _studio.Open(_editing);
        Go(Section.Studio);
    }

    [Command]
    private void Stay() => _closing = _switching = false;

    [Command]
    private void Exit()
    {
        _confirmed = true;
        Quit();
    }
}
