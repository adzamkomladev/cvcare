using CvCare.Application;
using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Desktop.Applications;
using CvCare.Desktop.Profile;
using CvCare.Desktop.Settings;
using CvCare.Desktop.Tailoring;

namespace CvCare.Desktop;

public enum Section
{
    Profile,
    Tailor,
    Applications,
    Settings,
}

/// <summary>The window: the sections down the side, and the page of the one that is open.</summary>
public sealed partial class CvCareApp : App
{
    private const float Narrow = 760;

    private readonly Workspace _workspace;
    private readonly ToastState _toasts = new();
    private readonly ProfilePage _profile;
    private readonly TailorPage _tailor;
    private readonly ApplicationsPage _applications;
    private readonly SettingsPage _settings;
    private Section _section = Section.Profile;
    private bool _loaded;

    public CvCareApp(Workspace workspace, CvTailor tailor, IApiKeyStore keys, string dataPath)
    {
        _workspace = workspace;
        _profile = new ProfilePage(workspace, _toasts);
        _tailor = new TailorPage(workspace, tailor, _toasts);
        _applications = new ApplicationsPage(workspace, _toasts);
        _settings = new SettingsPage(keys, _toasts, dataPath);
    }

    protected override async void Started(UiContext ui)
    {
        await _workspace.LoadAsync(CancellationToken.None);
        _profile.ShowSaved();
        _loaded = true;
    }

    protected override void Render()
    {
        bool narrow = Below(Narrow);
        using (Row().Grow().FillWidth().Direction(narrow ? Axis.Column : Axis.Row))
        {
            Sections(narrow);
            using (TabPanel(id: (int)_section, label: NameOf(_section)).Grow().FillWidth())
            {
                if (_loaded)
                {
                    Place(OpenPage());
                }
                else
                {
                    Spinner(label: "Opening your files");
                }
            }
        }

        Toasts(_toasts, ToastCommand);
    }

    private void Sections(bool narrow)
    {
        TabLook look = narrow ? TabLook.Underline : TabLook.Sidebar;
        using (Tabs(look, label: "Sections").Pad(12).Width(narrow ? null : 200))
        {
            foreach (Section section in Enum.GetValues<Section>())
            {
                Tab(NameOf(section), _section == section, OpenCommand(section), id: (int)section);
            }
        }
    }

    private Page OpenPage() => _section switch
    {
        Section.Profile => _profile,
        Section.Tailor => _tailor,
        Section.Applications => _applications,
        _ => _settings,
    };

    private static string NameOf(Section section) => section switch
    {
        Section.Profile => "Profile",
        Section.Tailor => "Tailor a CV",
        Section.Applications => "Applications",
        _ => "Settings",
    };

    [Command]
    private void Open(Section section) => _section = section;

    // No toast has an action yet. The command is what makes the window render again as one comes and goes.
    [Command]
    private void Toast()
    {
    }
}
