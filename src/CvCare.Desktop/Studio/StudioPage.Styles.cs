using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Studio;

/// <summary>What the studio does with a style: uses it, asks for one, keeps it.</summary>
public sealed partial class StudioPage
{
    private static readonly Swatch[] Swatches =
        [.. new[] { "Blue", "Green", "Teal", "Plum", "Red", "Black" }.Select(Swatch.Of)];

    internal void OpenDesigner()
    {
        _design = true;
        _showPage = false;
    }

    [Command]
    private void ApplyTemplate(Template template)
    {
        _form.Reorder(template.Order.Count > 0 ? template.Order : ["Summary", "Experience", "Education", "Skills"]);
        foreach (SectionForm section in _form.Sections)
        {
            section.Sidebar = template.Sidebar.Contains(section.Title);
        }

        Use(template.Style);
    }

    [Command]
    private void Use(PaperStyle style)
    {
        _form.Style = style;
        _color.Value = style.Accent;
        Refresh();
    }

    [Command]
    private async void Generate(bool online)
    {
        _designing = true;
        int revision = _revision;
        ILanguageModel? model = online ? services.Providers.Connect(workspace.Preferences.Connection) : null;
        DesignResult result = await StyleDesigner.DesignAsync(_form.Style, _prompt.Value, model, CancellationToken.None);
        _designing = false;
        if (result is PaperStyle style && revision == _revision)
        {
            Use(style);
        }
        else if (result is AiFailure failure)
        {
            toasts.Show(failure.Message, NoticeKind.Error);
        }
    }

    [Command]
    private void Keep(bool makeDefault)
    {
        Template template = new(_name.Value.Trim(), _form.Style)
        {
            Order = [.. _form.Sections.Select(section => section.Title)],
            Sidebar = [.. _form.Sections.Where(section => section.Sidebar).Select(section => section.Title)],
        };

        Store(p => makeDefault ? TemplateCatalog.WithDefault(p, template)
            : p with { Templates = [.. p.Templates, template] });
    }

    [Command]
    private void Remove(string name) =>
        Store(p => p with { Templates = [.. p.Templates.Where(t => t.Name != name)] });

    private async void Store(Func<Preferences, Preferences> change)
    {
        try
        {
            await workspace.UpdateAsync(change, CancellationToken.None);
            toasts.Show("Templates updated", NoticeKind.Success);
        }
        catch (StorageException problem)
        {
            toasts.Show(problem.Message, NoticeKind.Error);
        }
    }

    private sealed record Swatch(string Name, string Accent, ColorF Ink)
    {
        public static Swatch Of(string name)
        {
            string accent = StyleDesigner.Local(PaperStyle.Classic, name).Accent;
            return new Swatch(name, accent, ColorF.FromRgb(Convert.ToUInt32(accent[1..], 16)));
        }
    }
}
