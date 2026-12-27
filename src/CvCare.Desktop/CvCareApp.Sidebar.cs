using CvCare.Desktop.Components;
using CvCare.Desktop.Look;

namespace CvCare.Desktop;

/// <summary>The way around the app: down the side, or along the top of a narrow window.</summary>
public sealed partial class CvCareApp
{
    private const float Cramped = 620;

    private void Sidebar()
    {
        using (Column(id: "sidebar").Width(220).KeepSize().PadX(14).PadTop(8).PadBottom(10))
        {
            using (CurrentUi.TabStrip("Sections", Axis.Column))
            {
                Sections();
            }

            Spacer();
            Privacy();
        }
    }

    // Where the user's files are and that they are safe there. It leads to the page that says more.
    private void Privacy()
    {
        using (Row(id: "privacy", role: Role.Button, label: "Your files are encrypted. See where they are")
            .OnClick(OpenCommand(Section.Settings)).Gap(12).ItemsCenter().PadX(14).PadY(12).Radius(Colors.CardRadius)
            .Fill(Colors.Surface).Border(1, Colors.Border).HoverFill(Colors.Well))
        {
            Icon(Symbols.Shield, role: Role.Decoration).Size(22).KeepSize().TextColor(Colors.Success);
            using (Column().Share().Gap(1))
            {
                Text("Encrypted").Small().Bold();
                Text("Kept on this computer").Caption().Muted().Wrap();
            }
        }
    }

    private void Tabs()
    {
        using (Row(id: "tabs").PadX(20).PadY(8))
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
                section is Section.Applications ? _workspace.Applications.Count : 0,
                id: (int)section);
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
