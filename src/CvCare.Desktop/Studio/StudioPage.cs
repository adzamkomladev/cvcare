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
    : SectionPage
{
    private readonly PrintPreview _preview = new(services.Paper);
    private EditionForm _form = null!;
    private JobApplicationId? _application;
    private bool _design;
    private bool _showPage;
    private bool _newPreview;
    private int _previewRevision;
    private bool _reset;
    private bool _saving;
    private int _revision;

    public bool Changed { get; private set; }
    public bool EditingJob => _application is not null;

    private JobApplication? Application => workspace.History.Find(_application);

    public void Open(JobApplication? job = null)
    {
        _application = job?.Id;
        _open = null;
        _showPage = _design = false;
        Load(job is null ? workspace.Preferences.General : job.Edition);
        Changed = false;
    }

    private void Load(CvDocument? document)
    {
        _form = new EditionForm(document ?? Editions.Create(Application?.Cv ?? OfflineTailor.General(workspace.Profile),
            Application?.Layout ?? TemplateCatalog.Default(workspace.Preferences)));

        _color.Value = _form.Style.Accent;
        _revision++;
        _newPreview = true;
    }

    protected override bool Wide => true;

    protected override void Render()
    {
        using (Content("CV studio - CV Care"))
        {
            if (_application is not null && Application is null)
            {
                Empty(Symbols.Sheet, "This application has been deleted", "Its CV went with it. Your general CV is still here.").Dispose();
                return;
            }

            using (Header(Application?.Brief.Title ?? "General CV", Application?.Brief.Company ?? "Edit your content and preview the printed page."))
            {
                Button("Reset", AskResetCommand, ButtonKind.Ghost);
                CopyButton(CopyCommand);
                Button("Save draft", SaveCommand).Shortcut(Keys.S, KeyModifiers.Ctrl).Disabled(!Changed || _saving);
                Button("Export PDF", ExportCommand, ButtonKind.Primary).Bold().MinHeight(36);
            }

            bool compact = Below(Stacked);
            using (Row(id: "studio").Grow())
            {
                if (!compact || !_showPage)
                {
                    Editor(compact);
                }

                if (!compact || _showPage)
                {
                    RefreshPreview();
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

    // Setting a page takes a few milliseconds and only the latest edit waits, so the paper keeps up with the typing.
    [Command]
    private void Typed() => Refresh();

    private void Refresh()
    {
        _revision++;
        Changed = true;
    }

    private void RefreshPreview()
    {
        if (_previewRevision == _revision)
        {
            return;
        }

        _previewRevision = _revision;
        if (_newPreview)
        {
            _newPreview = false;
            _preview.Show(_form.Read());
        }
        else
        {
            _preview.Update(_form.Read());
        }
    }

    [Command]
    private void Design(bool design) => _design = design;

    [Command]
    private void Preview() => _showPage = !_showPage;

    [Command]
    private void AskReset() => _reset = true;

    [Command]
    private void CancelReset() => _reset = false;

    [Command]
    private void Reset()
    {
        _reset = false;
        Load(null);
        Changed = true;
    }
}
