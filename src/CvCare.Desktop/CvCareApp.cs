using CvCare.Application;
using CvCare.Application.Ports;
using CvCare.Desktop.Applications;
using CvCare.Desktop.Look;
using CvCare.Desktop.Profile;
using CvCare.Desktop.Settings;
using CvCare.Desktop.Studio;
using CvCare.Desktop.Tailoring;

namespace CvCare.Desktop;

public enum Section
{
    Profile,
    Studio,
    Tailor,
    Applications,
    Settings,
}

/// <summary>The window: the sections down the side, and the page of the one that is open.</summary>
public sealed partial class CvCareApp : App, IDisposable
{
    private const float Narrow = 760;

    private readonly Workspace _workspace;
    private readonly ToastState _toasts = new();
    private readonly ProfilePage _profile;
    private readonly StudioPage _studio;
    private readonly TailorPage _tailor;
    private readonly ApplicationsPage _applications;
    private readonly SettingsPage _settings;
    private Section _section = Section.Profile;
    private bool _onwards;
    private bool _loaded;

    public CvCareApp(Workspace workspace, DesktopServices services)
    {
        Theme = Palette.For(Appearance.System);
        _workspace = workspace;
        _profile = new ProfilePage(workspace, _toasts, services.Imports, open: Open);
        _studio = new StudioPage(workspace, services, _toasts);
        _tailor = new TailorPage(workspace, services, _toasts, _profile, edit: Edit, open: Open);
        _applications = new ApplicationsPage(workspace, _toasts, edit: Edit, open: Open);
        _settings = new SettingsPage(workspace, services, _toasts, wear: Wear);
    }

    protected override async void Started(UiContext ui)
    {
        await _workspace.LoadAsync(CancellationToken.None);
        _profile.ShowSaved();
        _settings.Loaded();
        Theme = Palette.For(_workspace.Preferences.Appearance);
        _loaded = true;
    }

    protected override void Render()
    {
        bool narrow = Below(Narrow);
        using (Column().Grow().FillWidth().Fill(Colors.App<Shades>().Quiet))
        {
            TopBar(narrow);
            Desk(narrow);
        }

        Toasts(_toasts, ToastCommand);
        Questions();
        CommandPalette(_palette, _finds, CloseCommand, "Search or jump to");
        Shortcut(Keys.K, KeyModifiers.Ctrl, FindCommand);
    }

    private void Desk(bool narrow)
    {
        using (Row(id: "desk").Grow().FillWidth().Direction(narrow ? Axis.Column : Axis.Row))
        {
            if (narrow)
            {
                Tabs();
            }
            else
            {
                Sidebar();
            }

            // The page is a sheet lying on the desk. In a narrow window it covers it.
            using (Column(id: "sheet").Grow().FillWidth().Clip().Fill(Colors.Surface).Border(narrow ? 0 : 1, Colors.Border)
                .Margin(narrow ? default : new Edges(0, 0, 10, 10)).Radius(narrow ? 0 : 16))
            {
                if (_loaded)
                {
                    OpenPage();
                }
                else
                {
                    Spinner(label: "Opening your files");
                }
            }
        }
    }

    public void Dispose()
    {
        _studio.Dispose();
        _workspace.Dispose();
    }

    private void OpenPage()
    {
        if (_workspace.PreferencesProblem is { } problem)
        {
            Banner(NoticeKind.Error, problem);
        }

        using (TabPanel(id: (int)_section, label: NameOf(_section)).Grow().FillWidth()
            .Morph("page").Transition(Moves.Page(_onwards)))
        {
            Place(_section switch
            {
                Section.Profile => _profile,
                Section.Studio => _studio,
                Section.Tailor => _tailor,
                Section.Applications => _applications,
                _ => _settings,
            });
        }
    }

    private void Go(Section section)
    {
        _onwards = section > _section;
        _section = section;
    }

    [Command]
    private void Open(Section section)
    {
        if (section is Section.Studio && _loaded)
        {
            Edit(null);
        }
        else if (_loaded)
        {
            Go(section);
        }
    }

    [Command]
    private async void Wear(Appearance appearance)
    {
        try
        {
            await _workspace.UpdateAsync(p => p with { Appearance = appearance }, CancellationToken.None);
            Theme = Palette.For(appearance);
        }
        catch (StorageException problem)
        {
            _toasts.Show(problem.Message, NoticeKind.Error);
        }
    }

    // No toast has an action yet. The command is what makes the window render again as one comes and goes.
    [Command]
    private void Toast()
    {
    }
}
