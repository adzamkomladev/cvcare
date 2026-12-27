using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Desktop.Components;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Tailoring;

/// <summary>The template and the provider, of the CV that is open or else of the next one.</summary>
public sealed partial class TailorPage
{
    private Template? _template;

    internal Template SelectedTemplate => _open?.Template ?? FormTemplate;
    internal TailoredCv? Preview => _open?.Job?.Cv;
    private Template FormTemplate => _template ?? TemplateCatalog.Default(workspace.Preferences);

    internal void UseTemplate(Template template)
    {
        if (_open is not { } run)
        {
            _template = template;
            return;
        }

        if (run.Saving)
        {
            toasts.Show("Wait for this application to finish saving.", NoticeKind.Warning);
            return;
        }

        // Restyling a checked result is local. The saved application remains a separate copy.
        if (template.Name != run.Template.Name || !template.SameLayout(run.Template))
        {
            run.SavedAs = null;
        }

        run.Template = template;
        if (run is { Job: not null, Busy: false })
        {
            _review.SetLayout(template);
        }
    }

    /// <summary>What was set up in Settings is for the next CV, and for the one that is open.</summary>
    internal void Connected(Connection connection)
    {
        _ai.Use(connection);
        if (_open is { Busy: false } run)
        {
            run.Ai.Use(connection);
        }
    }

    private void LayoutChoice()
    {
        using (Row(id: "layout").Gap(12).ItemsCenter())
        {
            CurrentUi.Miniature(FormTemplate.Style);
            using (Column().Share().Gap(3))
            {
                Text(FormTemplate.Name).Bold().Ellipsis();
                Text($"{FormTemplate.Style.Size} · {FormTemplate.Style.Typeface}").Small().Muted().Ellipsis();
            }

            Button("Browse templates", BrowseCommand, ButtonKind.Link);
        }
    }

    [Command]
    private void Browse() => open(Section.Templates);
}
