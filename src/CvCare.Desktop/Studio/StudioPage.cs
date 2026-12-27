using CvCare.Application;
using CvCare.Application.Export;
using CvCare.Application.Tailoring;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Studio;

/// <summary>Where a CV is arranged, styled and exported: the general one, or the one made for a job.</summary>
public sealed partial class StudioPage(Workspace workspace, DesktopServices services, ToastState toasts)
    : SectionPage, IDisposable
{
    private EditionForm _form = null!;
    private JobApplicationId? _application;
    private ImageSource? _image;
    private int _page;
    private int _pages;
    private bool _design;
    private bool _preview;
    private bool _reset;
    private bool _saving;
    private int _revision;

    public bool Changed { get; private set; }
    public bool EditingJob => _application is not null;

    private JobApplication? Application => workspace.Applications.FirstOrDefault(job => job.Id == _application);

    public void Dispose()
    {
        // A drawing still on its way is for a page that has closed.
        _revision++;
        _image?.Dispose();
    }

    public void Open(JobApplication? job = null)
    {
        _application = job?.Id;
        _preview = _design = false;
        Load(job is null ? workspace.Preferences.General : job.Edition);
        Changed = false;
    }

    private void Load(CvDocument? document)
    {
        _page = 0;
        _form = new EditionForm(document ?? Editions.Create(Application?.Cv ?? OfflineTailor.General(workspace.Profile),
            workspace.Preferences.DefaultStyle));
        if (document is null)
        {
            _form.Reorder(workspace.Preferences.DefaultOrder);
        }

        _color.Value = _form.Style.Accent;
        Refresh();
    }

    protected override void Render()
    {
        using (Content("CV studio - CV Care"))
        {
            bool deleted = _application is not null && Application is null;
            using (Header(
                Application?.Brief.Title ?? "General CV",
                "Choose what's on it and how it looks, then export it as a PDF."))
            {
                if (!deleted)
                {
                    Actions();
                }
            }

            if (deleted)
            {
                using (Body("deleted"))
                {
                    using (Empty(Symbols.Sheet, "This application has been deleted", "Its CV went with it. Your general CV is still here."))
                    {
                    }
                }

                return;
            }

            bool compact = Below(Stacked);
            using (Row(id: "studio").Grow())
            {
                if (!compact || !_preview)
                {
                    Editor(compact);
                }

                if (!compact || _preview)
                {
                    Desk(compact);
                }
            }
        }

        if (_reset)
        {
            Confirm(
                "Reset this draft?",
                "Replace these edits with the latest profile or the original tailored CV.",
                "Reset",
                ResetCommand,
                CancelResetCommand,
                kind: ButtonKind.Destructive);
        }
    }

    private void Actions()
    {
        using (Row(id: "actions").Gap(8).ItemsCenter().Bold().WrapItems())
        {
            Button("Reset", AskResetCommand, ButtonKind.Ghost);
            Button(Icons.Copy, "Copy", CopyCommand, label: "Copy as Markdown");
            Button("Save draft", SaveCommand).Disabled(!Changed || _saving);
            Button("Export PDF", ExportCommand, ButtonKind.Primary).Bold();
        }
    }

    // Typing draws the page once it pauses; anything else draws it at once.
    [Command]
    private async void Typed()
    {
        Changed = true;
        int revision = ++_revision;
        await Task.Delay(140);
        if (revision == _revision)
        {
            Draw(services.Paper.Preview(_form.Read(), _page));
        }
    }

    private void Refresh()
    {
        _revision++;
        Changed = true;
        Draw(services.Paper.Preview(_form.Read(), _page));
    }

    private void Draw(PaperPreview preview)
    {
        _pages = preview.Pages;
        _page = Math.Min(_page, _pages - 1);
        _image?.Dispose();
        _image = ImageSource.FromEncoded(preview.Png);
    }

    [Command]
    private void Page(int direction)
    {
        _page = Math.Clamp(_page + direction, 0, _pages - 1);
        bool changed = Changed;
        Refresh();
        Changed = changed;
    }

    [Command]
    private void Design(bool design) => _design = design;

    [Command]
    private void Preview() => _preview = !_preview;

    [Command]
    private void AskReset() => _reset = true;

    [Command]
    private void CancelReset() => _reset = false;

    [Command]
    private void Reset()
    {
        _reset = false;
        Load(null);
    }
}
