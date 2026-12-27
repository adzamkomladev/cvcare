using CvCare.Desktop.Look;

namespace CvCare.Desktop;

/// <summary>The way around the app: down the side, or along the top of a narrow window.</summary>
public sealed partial class CvCareApp
{
    private const float Cramped = 620;
    private const float LogoHeight = 38;

    private void Sidebar()
    {
        using (Column(id: "sidebar").Width(232).KeepSize().PadX(12).PadY(20)
            .Fill(Colors.App<Shades>().Quiet).Border(new Edges(End: 1), Colors.Border))
        {
            using (Row().PadX(8).PadBottom(20))
            {
                Image(Brand.Logo(Colors.IsDark), label: Brand.Name).Size(LogoHeight * Brand.LogoShape, LogoHeight);
            }

            using (Tabs(TabLook.Sidebar, label: "Sections").Gap(4))
            {
                Sections(sidebar: true);
            }

            Spacer();
            using (Row().Gap(8).ItemsCenter().PadX(10).PadTop(14).Border(new Edges(Top: 1), Colors.Border))
            {
                Box().Size(7).Radius(4).Fill(Colors.Success);
                Text("Encrypted on this computer").Caption().Muted().Wrap().Grow();
            }
        }
    }

    private void Sections(bool sidebar)
    {
        bool cramped = Below(Cramped);
        foreach (Section section in Enum.GetValues<Section>())
        {
            bool open = _section == section;
            int count = section is Section.Applications ? _workspace.Applications.Count : 0;
            Element<Command> tab = Tab(
                cramped ? ShortNameOf(section) : NameOf(section),
                open,
                OpenCommand(section),
                cramped ? null : IconOf(section),
                count,
                id: (int)section);
            if (sidebar)
            {
                tab.Border(1, open ? Colors.App<Shades>().AccentEdge : ColorF.Transparent);
            }

            if (sidebar && open)
            {
                tab.Fill(Colors.App<Shades>().AccentSoft).HoverFill(Colors.App<Shades>().AccentSoft);
            }
        }
    }

    private string NameOf(Section section) => section switch
    {
        Section.Profile => "Profile",
        Section.Studio when _studio.EditingJob => "CV studio",
        Section.Studio => "General CV",
        Section.Tailor => "Tailor a CV",
        Section.Applications => "Applications",
        _ => "Settings",
    };

    private string ShortNameOf(Section section) => section switch
    {
        Section.Studio => "CV",
        Section.Tailor => "Tailor",
        Section.Applications => "Jobs",
        _ => NameOf(section),
    };

    private static VectorPath IconOf(Section section) => section switch
    {
        Section.Profile => Symbols.Person,
        Section.Studio => Symbols.Sheet,
        Section.Tailor => Symbols.Sparkle,
        Section.Applications => Symbols.Briefcase,
        _ => Symbols.Sliders,
    };
}
