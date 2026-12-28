using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Settings;

public sealed partial class SettingsPage
{
    private readonly SelectState _styles = new();
    private Preferences? _listed;
    private Template[] _layouts = [];
    private SelectOption[] _options = [];
    private Template? _layout;

    private void RefreshLayouts()
    {
        if (_listed == workspace.Preferences)
        {
            return;
        }

        _listed = workspace.Preferences;
        Template current = TemplateCatalog.Default(_listed);
        _layouts = [.. _listed.Templates, .. TemplateCatalog.BuiltIn];
        if (!_layouts.Contains(current))
        {
            _layouts = [current, .. _layouts];
        }

        if (_layout is not null && !_layouts.Contains(_layout))
        {
            _layout = null;
        }

        _styles.Selected = Array.IndexOf(_layouts, _layout ?? current);
        _options = [.. _layouts.Select(t => new SelectOption(t.Name, TemplateCatalog.Description(t), Symbols.Sheet))];
    }

    private void LayoutDefaults()
    {
        RefreshLayouts();
        Template selected = _layouts[_styles.Selected];
        PaperStyle style = selected.Style;
        using (Sheet("defaults"))
        {
            Heading("CV layout & export", "Use this template for new CVs. Saved applications keep their own layout.");
            bool narrow = Below(900);
            using (Row().Gap(16).Direction(narrow ? Axis.Column : Axis.Row))
            {
                using (Column().Gap(7).Share(!narrow).FillWidth(narrow))
                {
                    Text("Default template").Small().Bold();
                    Select(_styles, _options, LayoutCommand, label: "Default template").FillWidth().MinHeight(40);
                }

                using (Row().Gap(14).ItemsCenter().Share(!narrow).FillWidth(narrow))
                {
                    CurrentUi.Miniature(style);
                    using (Column().Share().Gap(3))
                    {
                        Text($"{style.Size}  ·  {style.Typeface}  ·  {style.Points} pt").Bold();
                        Text(style.Columns switch
                        {
                            Columns.Left => "Left sidebar",
                            Columns.Right => "Right sidebar",
                            _ => "Single column",
                        }).Small().Muted();
                    }
                }
            }
        }
    }

    private void AppearanceOptions()
    {
        using (Sheet("appearance"))
        {
            Heading("Appearance", "Theme changes take effect immediately.");
            using (Row(id: "themes", role: Role.RadioGroup, label: "Theme").RovingFocus(Roving.Segments).Gap(10))
            {
                ThemeChoice(Appearance.System, Symbols.Monitor);
                ThemeChoice(Appearance.Light, Symbols.Sun);
                ThemeChoice(Appearance.Dark, Symbols.Moon);
            }
        }
    }

    private void ThemeChoice(Appearance appearance, VectorPath icon)
    {
        bool active = workspace.Preferences.Appearance == appearance;
        bool compact = Below(620);
        using (Row(id: (int)appearance, role: Role.RadioButton, label: appearance.ToString()).Checked(active)
            .OnClick(WearCommand(appearance)).Share().Gap(8).ItemsCenter().Pad(compact ? 9 : 12).Radius(10)
            .Fill(active ? Colors.App<Shades>().AccentSoft.WithAlpha(0.5f) : Colors.Surface).HoverFill(Colors.Well)
            .Border(1, active ? Colors.Accent : Colors.Border).Direction(compact ? Axis.Column : Axis.Row))
        {
            Icon(icon, role: Role.Decoration).Size(18).TextColor(active ? Colors.AccentText : Colors.MutedText);
            Text(appearance.ToString()).Small().Bold(active).Grow(!compact);
            if (active && !compact)
            {
                Icon(Icons.Check, role: Role.Decoration).Size(16).TextColor(Colors.AccentText);
            }
        }
    }

    private void Storage()
    {
        using (Sheet("storage"))
        {
            Heading("Your data", services.Encrypted
                ? "New saves use your system keyring. PDF and clipboard exports are unencrypted."
                : "Sample workspace. These test files are separate from your personal data.");
            if (services.Documents is { } documents)
            {
                Protection(documents);
            }

            using (Row().Gap(8).ItemsCenter().Fill(Colors.Well).Pad(12).Radius(8))
            {
                Icon(Symbols.Folder, role: Role.Decoration).Size(18).Muted();
                Text(services.DataPath).Small().Wrap().Share();
                Button(Icons.Copy, CopyPathCommand, ButtonKind.Ghost, label: "Copy folder path").Tooltip("Copy folder path");
            }

            Rule();
            using (Row().Gap(10).ItemsCenter().WrapItems())
            {
                Image(Brand.Mark, role: Role.Decoration).Size(26);
                Text(Brand.Name).Bold();
                Text(Brand.Version).Muted();
                Text(Brand.Build).Small().Muted().Grow();
                Button("Copy version", VersionCommand, ButtonKind.Link);
            }
        }
    }

    [Command]
    private void Layout() => _layout = _layouts[_styles.Selected];

    [Command]
    private void Wear(Appearance appearance) => wear(appearance);

    [Command]
    private void Version()
    {
        SetClipboard(Brand.Name + " " + Brand.Version + " (" + Brand.Build + ")");
        toasts.Show("Version copied", NoticeKind.Success);
    }

    [Command]
    private void CopyPath()
    {
        SetClipboard(services.DataPath);
        toasts.Show("Folder path copied", NoticeKind.Success);
    }
}
