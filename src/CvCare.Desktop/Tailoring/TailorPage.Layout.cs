using CvCare.Application.Export;
using CvCare.Desktop.Components;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Tailoring;

public sealed partial class TailorPage
{
    private Template? _template;

    internal Template SelectedTemplate => _template ?? TemplateCatalog.Default(workspace.Preferences);
    internal TailoredCv? Preview => _job?.Cv;

    internal void UseTemplate(Template template)
    {
        if (_saving)
        {
            toasts.Show("Wait for this application to finish saving.", NoticeKind.Warning);
            return;
        }

        _template = template;
        if (_job is not null)
        {
            // Restyling a checked result is local. The saved application remains a separate copy.
            bool different = template.Name != _review.Layout.Name || !template.SameLayout(_review.Layout);
            if (different)
            {
                _saved = null;
            }

            _review.SetLayout(template);
        }
    }

    private void LayoutChoice()
    {
        Template selected = SelectedTemplate;
        using (Row(id: "layout").Gap(12).ItemsCenter())
        {
            CurrentUi.Miniature(selected.Style);
            using (Column().Share().Gap(3))
            {
                Text(selected.Name).Bold().Ellipsis();
                Text($"{selected.Style.Size} · {selected.Style.Typeface}").Small().Muted();
            }

            Button("Browse templates", BrowseCommand, ButtonKind.Link);
        }
    }

    [Command]
    private void Browse() => open(Section.Templates);
}
