using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Studio;

/// <summary>The part of the studio that says how the CV looks.</summary>
public sealed partial class StudioPage
{
    private const float SettingWidth = 92;

    private readonly TextEditor _name = new();
    private readonly TextEditor _color = new();
    private readonly TextEditor _prompt = new();
    private bool _designing;

    private void Templates()
    {
        PaperStyle style = _form.Style;
        Starts();
        Colour(style);
        Layout(style);
        Request();
        Naming();
    }

    private void Starts()
    {
        using (Group("Templates", "A place to start from. Your words stay as they are."))
        {
            using (Row().Gap(8).WrapItems())
            {
                foreach (Template template in TemplateCatalog.BuiltIn)
                {
                    Button(template.Name, ApplyTemplateCommand(template), id: template.Name)
                        .Tooltip(TemplateCatalog.Description(template));
                }

                Button("Default", ApplyTemplateCommand(TemplateCatalog.Default(workspace.Preferences)));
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
        using (Group("Layout", "How the page is set out."))
        {
            Choice("Paper", style.Size, value => style with { Size = value });
            Choice("Sidebar", style.Columns, value => style with { Columns = value });
            Choice("Font", style.Typeface, value => style with { Typeface = value });
            Choice("Header", style.Header, value => style with { Header = value });
            using (Setting("Links"))
            {
                SocialLinks(style);
            }
            Choice("Headings", style.Headings, value => style with { Headings = value });
            Choice("Paragraphs", style.Alignment, value => style with { Alignment = value });
            Choice("Bullets", style.Marker, value => style with { Marker = value });
            Choice("Skills", style.Skills, value => style with { Skills = value });
            Scale("Font size", style.Points, 9, 14, points => style with { Points = points });
            Scale("Spacing", style.Spacing, 2, 10, spacing => style with { Spacing = spacing });
        }
    }

    private void SocialLinks(PaperStyle style)
    {
        using (Row().Share().Gap(12).ItemsCenter().WrapItems())
        {
            Checkbox("Show social icons", style.SocialIcons, UseCommand(style with { SocialIcons = !style.SocialIcons }))
                .Tooltip("Add GitHub, LinkedIn or other profile URLs to Contact. Separate links with spaces.");
            Text("\uF09B  \uF08C  \uE61B", role: Role.Decoration).Font(Faces.Print(PrintFace.Social)).Muted();
        }
    }

    private void Colour(PaperStyle style)
    {
        using (Group("Colour", "One accent, dark enough to read in print."))
        {
            using (Row().Gap(10).WrapItems())
            {
                foreach (Swatch swatch in Swatches)
                {
                    bool on = style.Accent == swatch.Accent;
                    Button(Icons.Check, UseCommand(style with { Accent = swatch.Accent }), ButtonKind.Ghost, id: swatch.Name, label: swatch.Name)
                        .Size(30).Pad(0).Radius(15).Border(1, Colors.Border).Fill(swatch.Ink).HoverFill(swatch.Ink).Scale(on ? 1.15f : 1).Animate(Moves.Glide)
                        .TextColor(on ? ColorF.White : swatch.Ink).Tooltip(swatch.Name);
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
        using (Group("Describe a style", "Say what you want and the settings above follow."))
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
        using (Group("Keep this style", "Use it again for the next CV."))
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
                    || TemplateCatalog.BuiltIn.Any(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    || kept.Any(template => template.Name.Equals(name, StringComparison.OrdinalIgnoreCase)));
                Button("Set as default", KeepCommand(true));
            }
        }
    }

    private Container<Command> Group(string title, string about)
    {
        Container<Command> group = Column(id: title, role: Role.Group, label: title).Gap(14);
        using (Column().Gap(2))
        {
            Text(title).AsHeading();
            Text(about).Small().Muted().Wrap();
        }

        return group;
    }

    private void Choice<T>(string title, T selected, Func<T, PaperStyle> change) where T : struct, Enum
    {
        using (Setting(title))
        using (CurrentUi.Options(title).Share())
        {
            foreach (T item in Enum.GetValues<T>())
            {
                Segment($"{item}", selected.Equals(item), UseCommand(change(item)), id: item.GetHashCode());
            }
        }
    }

    private void Scale(string title, int value, int min, int max, Func<int, PaperStyle> change)
    {
        using (Setting(title))
        {
            Button(Icons.Minus, UseCommand(change(value - 1)), ButtonKind.Ghost, label: $"Reduce {title}").Disabled(value == min);
            Text($"{value}").Bold().Width(28).TextAlign(TextAlign.Center);
            Button(Icons.Plus, UseCommand(change(value + 1)), ButtonKind.Ghost, label: $"Increase {title}").Disabled(value == max);
        }
    }

    private Container<Command> Setting(string title)
    {
        Container<Command> setting = Row(id: title).Gap(8).ItemsCenter();
        Text(title).Small().Muted().Width(SettingWidth);
        return setting;
    }
}
