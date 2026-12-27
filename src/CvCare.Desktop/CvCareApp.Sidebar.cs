using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;

namespace CvCare.Desktop;

/// <summary>Section navigation and the local profile that owns this workspace.</summary>
public sealed partial class CvCareApp
{
    private const float Cramped = 620;
    private const float RailWidth = 220;
    private static readonly ColorF Rail = ColorF.FromRgb(0x271A20);
    private static readonly ColorF Pearl = ColorF.FromRgb(0xFFF8F0);
    private static readonly ColorF Rose = ColorF.FromRgb(0xFFA899);
    private ColorF Canvas => _section is Section.Settings or Section.Profile or Section.Applications or Section.Tailor
        ? Colors.Background : Colors.Surface;

    private void Sidebar()
    {
        using (Column(id: "sidebar").Width(RailWidth).KeepSize().Fill(Rail).PadX(14).PadTop(16).PadBottom(12))
        {
            using (Column(id: "navigation", role: Role.TabList, label: "Sections").RovingFocus(Roving.Tabs)
                .Gap(4).ScrollY().Grow())
            {
                Navigation(Section.Profile);
                Navigation(Section.Studio);
                Navigation(Section.Tailor);
                Navigation(Section.Templates);
                Navigation(Section.Applications);
                Box(role: Role.Decoration).Height(1).FillWidth().Fill(Pearl.WithAlpha(0.13f)).Margin(new Edges(10));
                Navigation(Section.Settings);
            }

            if (_loaded && _workspace.Profile.Contact.FullName.Length > 0)
            {
                Identity();
            }

            Privacy();
        }
    }

    private void Navigation(Section section)
    {
        bool active = _section == section;
        ColorF ink = active ? Pearl : Pearl.WithAlpha(0.82f);
        using (Row(id: (int)section, role: Role.Tab, label: NameOf(section)).Selected(active)
            .OnClick(OpenCommand(section)).ItemsCenter().PadX(13).Gap(12).Height(42).KeepSize()
            .Radius(10).Fill(Pearl.WithAlpha(active ? 0.13f : 0)).HoverFill(Pearl.WithAlpha(0.17f)))
        {
            Icon(IconOf(section), role: Role.Decoration).Size(18).TextColor(active ? Rose : ink);
            Text(NameOf(section)).TextColor(ink).Bold(active).Grow().Ellipsis();
            if (section is Section.Templates or Section.Applications)
            {
                int count = section == Section.Templates
                    ? TemplateCatalog.BuiltIn.Count + _workspace.Preferences.Templates.Count : _workspace.Applications.Count;
                Text($"{count}").Caption().TextColor(ink).PadX(7).PadY(2).Radius(6).Fill(Pearl.WithAlpha(0.09f));
            }
        }
    }

    private void Identity()
    {
        var profile = _workspace.Profile;
        using (Row(id: "person", role: Role.Button, label: "Open your profile").OnClick(OpenCommand(Section.Profile))
            .Gap(10).ItemsCenter().Pad(10).Radius(10).HoverFill(Pearl.WithAlpha(0.1f)))
        {
            using (Row().Size(33).KeepSize().Center().Fill(ColorF.FromRgb(0xFFE1DC)).Radius(17))
            {
                Text(_profile.Initials).TextColor(Rail).Small().Bold();
            }

            using (Column().Share().Gap(3))
            {
                Text(profile.Contact.FullName).Small().TextColor(Pearl).Bold().Ellipsis();
                Text(profile.Headline).Caption().TextColor(Pearl.WithAlpha(0.72f)).Ellipsis();
            }
        }
    }

    private void Privacy()
    {
        Box(role: Role.Decoration).FillWidth().Height(1).Fill(Pearl.WithAlpha(0.13f)).Margin(new Edges(0, 8));
        string status = _encrypted ? "Encrypted" : "Sample data";
        using (Row(id: "privacy", role: Role.Button, label: $"{status} · CV Care {Brand.Version}")
            .OnClick(OpenCommand(Section.Settings)).Tooltip("Local data and version")
            .Gap(7).ItemsCenter().Pad(10).Radius(8).HoverFill(Pearl.WithAlpha(0.10f)))
        {
            Icon(_encrypted ? Symbols.Shield : Symbols.Folder, role: Role.Decoration).Size(15)
                .TextColor(_encrypted ? ColorF.FromRgb(0x80DCB2) : Rose);
            Text(status).Caption().Grow().TextColor(Pearl);
            Text(Brand.Version).Caption().TextColor(Pearl.WithAlpha(0.8f)).Ellipsis();
        }
    }

    private void ProviderLink()
    {
        Connection active = _workspace.Preferences.Connection;
        bool local = active.Provider == Provider.Offline;
        using (Row(id: "provider", role: Role.Button, label: "Provider settings").OnClick(OpenCommand(Section.Settings))
            .Gap(7).ItemsCenter().PadX(10).PadY(6).Radius(8).HoverFill(Colors.Well))
        {
            Icon(local ? Symbols.Monitor : Symbols.Sparkle, role: Role.Decoration).Size(16).TextColor(Colors.AccentText);
            Text($"Default · {active.Provider}").Small().Bold();
            Icon(Symbols.Sliders, role: Role.Decoration).Size(14).Muted();
        }
    }

    private void Tabs()
    {
        using (Row(id: "tabs").PadX(Below(460) ? 10 : 20).PadY(8))
        {
            using (CurrentUi.TabStrip("Sections"))
            {
                Sections();
            }
        }
    }

    private void Sections()
    {
        bool cramped = Below(Cramped);
        foreach (Section section in Enum.GetValues<Section>())
        {
            Tab(
                cramped ? ShortNameOf(section) : NameOf(section),
                _section == section,
                OpenCommand(section),
                cramped ? null : IconOf(section),
                !cramped && section is Section.Applications ? _workspace.Applications.Count : 0,
                id: (int)section);
        }
    }

    private string NameOf(Section section) => section switch
    {
        Section.Profile => "Profile",
        Section.Studio when _studio.EditingJob => "CV studio",
        Section.Studio => "General CV",
        Section.Tailor => "Tailor a CV",
        Section.Templates => "Templates",
        Section.Applications => "Applications",
        _ => "Settings",
    };

    private string ShortNameOf(Section section) => section switch
    {
        Section.Studio => "CV",
        Section.Tailor => "Tailor",
        Section.Templates => "Styles",
        Section.Applications => "Jobs",
        Section.Settings when Below(460) => "Setup",
        _ => NameOf(section),
    };

    private static VectorPath IconOf(Section section) => section switch
    {
        Section.Profile => Symbols.Person,
        Section.Studio => Symbols.Sheet,
        Section.Tailor => Symbols.Sparkle,
        Section.Templates => Symbols.Templates,
        Section.Applications => Symbols.Briefcase,
        _ => Symbols.Sliders,
    };
}
