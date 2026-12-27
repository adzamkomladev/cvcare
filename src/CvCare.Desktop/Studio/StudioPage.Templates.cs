using CvCare.Application.Ai;
using CvCare.Desktop.Look;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Studio;

/// <summary>The part of the studio that says how the CV looks.</summary>
public sealed partial class StudioPage
{
    private readonly TextEditor _name = new();
    private readonly TextEditor _color = new();
    private readonly TextEditor _prompt = new();
    private bool _designing;

    private void Templates()
    {
        PaperStyle style = _form.Style;
        Starts();
        Layout(style);
        Colour(style);
        Request();
        Naming();
    }

    private void Starts()
    {
        using (Panel("Templates", "A place to start from. Your words stay as they are."))
        {
            using (Row().Gap(8).WrapItems())
            {
                Button("Classic", UseCommand(PaperStyle.Classic));
                Button("Modern", UseCommand(PaperStyle.Modern));
                Template usual = new("Default", workspace.Preferences.DefaultStyle) { Order = workspace.Preferences.DefaultOrder };
                Button("Default", ApplyTemplateCommand(usual));
            }

            foreach (Template template in workspace.Preferences.Templates)
            {
                using (Row(id: template.Name).Gap(8).ItemsCenter())
                {
                    Button(template.Name, ApplyTemplateCommand(template)).Grow();
                    Button(Symbols.Bin, RemoveCommand(template.Name), ButtonKind.Ghost, label: $"Remove {template.Name}")
                        .Tooltip("Remove this template");
                }
            }
        }
    }

    private void Layout(PaperStyle style)
    {
        using (Panel("Layout", "How the page is set out."))
        {
            Choice("Paper", style.Size, value => style with { Size = value });
            Choice("Sidebar", style.Columns, value => style with { Columns = value });
            Choice("Font", style.Typeface, value => style with { Typeface = value });
            Choice("Header", style.Header, value => style with { Header = value });
            Choice("Headings", style.Headings, value => style with { Headings = value });
            Choice("Paragraphs", style.Alignment, value => style with { Alignment = value });
            Choice("Bullets", style.Marker, value => style with { Marker = value });
            Choice("Skills", style.Skills, value => style with { Skills = value });
            Scale("Font size", style.Points, 9, 14, points => style with { Points = points });
            Scale("Spacing", style.Spacing, 2, 10, spacing => style with { Spacing = spacing });
        }
    }

    private void Colour(PaperStyle style)
    {
        using (Panel("Colour", "One accent, dark enough to read in print."))
        {
            using (Row().Gap(10).WrapItems())
            {
                foreach (Swatch swatch in Swatches)
                {
                    bool on = style.Accent == swatch.Accent;
                    Button(Icons.Check, UseCommand(style with { Accent = swatch.Accent }), ButtonKind.Ghost, id: swatch.Name, label: swatch.Name)
                        .Size(32).Pad(0).Radius(16).Fill(swatch.Ink).HoverFill(swatch.Ink)
                        .TextColor(on ? ColorF.FromRgb(0xFFFFFF) : swatch.Ink).Tooltip(swatch.Name);
                }
            }

            bool readable = PaperStyle.Readable(_color.Value);
            using (Field("Accent", readable ? null : "Use a dark #RRGGBB with 4.5 to 1 contrast on white").FillWidth())
            {
                using (Row().Gap(8).FillWidth())
                {
                    TextField(_color, label: "Accent").MinHeight(36).Grow();
                    Button("Apply colour", UseCommand(style with { Accent = _color.Value })).Disabled(!readable);
                }
            }
        }
    }

    private void Request()
    {
        using (Panel("Describe a style", "Say what you want and the settings above follow.", Symbols.Sparkle))
        {
            TextField(_prompt, "Compact, teal, serif, right sidebar", label: "Describe a style").MinHeight(36).FillWidth();
            using (Row().Gap(8).WrapItems())
            {
                bool empty = string.IsNullOrWhiteSpace(_prompt.Value) || _designing;
                Button("Design offline", GenerateCommand(false)).Disabled(empty);
                if (workspace.Preferences.Connection.Provider is not Provider.Offline)
                {
                    Button("Send style request to AI", GenerateCommand(true)).Disabled(empty);
                }
            }
        }
    }

    private void Naming()
    {
        using (Panel("Keep this style", "Use it again for the next CV."))
        {
            using (Field("Template name").FillWidth())
            {
                TextField(_name).MinHeight(36);
            }

            using (Row().Gap(8).WrapItems())
            {
                string name = _name.Value.Trim();
                IReadOnlyList<Template> kept = workspace.Preferences.Templates;
                Button("Save template", KeepCommand(false)).Disabled(name.Length is 0 or > 50 || kept.Count >= 50
                    || kept.Any(template => template.Name.Equals(name, StringComparison.OrdinalIgnoreCase)));
                Button("Set as default", KeepCommand(true));
            }
        }
    }

    private void Choice<T>(string title, T selected, Func<T, PaperStyle> change) where T : struct, Enum
    {
        using (Column(id: title).Gap(6))
        {
            Text(title).Small().Bold();
            using (Segmented(label: title).WrapItems().AlignSelf(Align.Start))
            {
                foreach (T item in Enum.GetValues<T>())
                {
                    Segment($"{item}", selected.Equals(item), UseCommand(change(item)), id: item.GetHashCode());
                }
            }
        }
    }

    private void Scale(string title, int value, int min, int max, Func<int, PaperStyle> change)
    {
        using (Row(id: title).Gap(8).ItemsCenter())
        {
            Text(title).Small().Bold().Grow();
            Button(Icons.Minus, UseCommand(change(value - 1)), label: $"Reduce {title}").Disabled(value == min);
            Text($"{value}").Bold().Width(28).TextAlign(TextAlign.Center);
            Button(Icons.Plus, UseCommand(change(value + 1)), label: $"Increase {title}").Disabled(value == max);
        }
    }
}
