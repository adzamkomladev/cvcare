using CvCare.Application;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Templates;

/// <summary>Browse the same layouts used by the studio, with an actual print preview.</summary>
public sealed partial class TemplatesPage(Workspace workspace, IPaper paper, ToastState toasts, Action<Template> use,
    Action design)
    : SectionPage, IDisposable
{
    private readonly PrintPreview _preview = new(paper);
    private Template _choice = null!;
    private TailoredCv _cv = null!;
    private bool _example;
    private bool _showPage;
    private bool _saving;
    private bool _remove;

    protected override bool Wide => true;

    public void Dispose() => _preview.Dispose();

    public void Open(Template choice, TailoredCv? result)
    {
        _example = result is null && !workspace.Profile.HasEvidence;
        _cv = result ?? OfflineTailor.General(_example ? Example.Profile : workspace.Profile);
        _showPage = false;
        SelectLayout(choice);
    }

    protected override void Render()
    {
        bool narrow = Below(1000);
        using (Content("Templates - CV Care"))
        {
            using (Header("Templates", Below(620) ? "" : "Choose a layout for this CV or set a default for future drafts."))
            {
                if (narrow)
                {
                    Button(_showPage ? "All templates" : "Preview", ToggleCommand);
                }

                Button("Use for tailoring", UseCommand, ButtonKind.Primary).Bold();
            }

            using (Row(id: "templates").Grow())
            {
                if (!narrow || !_showPage)
                {
                    Library(narrow);
                }

                if (!narrow || _showPage)
                {
                    using (Column(id: "preview").Share(57).Fill(Colors.App<Shades>().Quiet).Gap(12)
                        .Pad(20).ScrollY().Scrollbars())
                    {
                        using (Row().ItemsCenter().Gap(12))
                        {
                            Text(_choice.Name).AsHeading().Grow().Ellipsis();
                            Text(_example ? "Sample CV" : Format($"{_choice.Style.Size} · Print preview"))
                                .Small().Muted();
                        }

                        Place(_preview);
                    }
                }
            }
        }

        if (_remove)
        {
            Confirm("Remove this template?", "Existing drafts and your default will stay as they are.",
                "Remove", RemoveCommand, CancelCommand, kind: ButtonKind.Destructive);
        }
    }

    private void Library(bool narrow)
    {
        float side = narrow ? 20 : 30;
        using (Column(id: "library").Share(43).Gap(12))
        {
            using (Row(id: "selection").PadX(side).Gap(8).ItemsCenter())
            {
                Text(_choice.Name).Bold().Ellipsis().Grow();
                Button("Set as default", DefaultCommand).Disabled(_saving || IsDefault(_choice));
            }

            Cards(side);
        }
    }

    private void Cards(float side)
    {
        using (Column(id: "cards").Grow().Gap(12).PadX(side).PadBottom(20).ScrollY().Scrollbars())
        {
            using (Row().Gap(8).ItemsCenter())
            {
                Text("My templates").AsHeading().Grow();
                Button("Open designer", DesignCommand, ButtonKind.Link);
            }

            if (workspace.Preferences.Templates.Count == 0)
            {
                Text("Customise a layout in the CV editor and save it here with a name.").Small().Muted().Wrap();
            }

            foreach (Template template in workspace.Preferences.Templates)
            {
                Card(template, true);
            }

            Text("Built-in templates").AsHeading().Margin(new Edges(Top: 6));
            using (Column(id: "presets").Gap(12))
            {
                foreach (Template template in TemplateCatalog.BuiltIn)
                {
                    Card(template, false);
                }
            }
        }
    }

    private bool IsDefault(Template template) => TemplateCatalog.IsDefault(workspace.Preferences, template);

    private void SelectLayout(Template template)
    {
        _choice = template;
        _preview.Show(Editions.Create(_cv, template));
    }

    [Command]
    private void Choose(Template template) => SelectLayout(template);

    [Command]
    private void Toggle() => _showPage = !_showPage;

    [Command]
    private void Use() => use(_choice);

    [Command]
    private void Design() => design();

    [Command]
    private void Default()
    {
        Template choice = _choice;
        Store(p => TemplateCatalog.WithDefault(p, choice), "Default template saved");
    }

    [Command]
    private void AskRemove(Template template)
    {
        SelectLayout(template);
        _remove = true;
    }

    [Command]
    private void Cancel() => _remove = false;

    [Command]
    private void Remove()
    {
        _remove = false;
        Template removed = _choice;
        Store(p => p with { Templates = [.. p.Templates.Where(t => t != removed)] }, "Template removed");
    }

    private async void Store(Func<Preferences, Preferences> change, string message)
    {
        _saving = true;
        try
        {
            await workspace.UpdateAsync(change, CancellationToken.None);
            if (!TemplateCatalog.BuiltIn.Contains(_choice) && !workspace.Preferences.Templates.Contains(_choice))
            {
                SelectLayout(TemplateCatalog.Default(workspace.Preferences));
            }

            toasts.Show(message, NoticeKind.Success);
        }
        catch (StorageException error)
        {
            toasts.Show(error.Message, NoticeKind.Error);
        }
        finally
        {
            _saving = false;
        }
    }
}
