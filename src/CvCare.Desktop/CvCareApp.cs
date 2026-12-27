using CvCare.Application;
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
    private bool _loaded;

    public CvCareApp(Workspace workspace, DesktopServices services)
    {
        Theme = Palette.System;
        _workspace = workspace;
        _profile = new ProfilePage(workspace, _toasts, services.Imports);
        _studio = new StudioPage(workspace, services, _toasts);
        _tailor = new TailorPage(workspace, services, _toasts, _profile, edit: Edit, open: Open);
        _applications = new ApplicationsPage(workspace, _toasts, edit: Edit, open: Open);
        _settings = new SettingsPage(workspace, services, _toasts);
    }

    protected override async void Started(UiContext ui)
    {
        await _workspace.LoadAsync(CancellationToken.None);
        _profile.ShowSaved();
        _settings.Loaded();
        _loaded = true;
    }

    protected override void Render()
    {
        bool narrow = Below(Narrow);
        using (Row().Grow().FillWidth().Direction(narrow ? Axis.Column : Axis.Row))
        {
            if (narrow)
            {
                using (Tabs(label: "Sections").PadX(12).BorderBottom(1, Colors.Border))
                {
                    Sections(sidebar: false);
                }
            }
            else
            {
                Sidebar();
            }

            using (TabPanel(id: (int)_section, label: NameOf(_section)).Grow().FillWidth())
            {
                if (_loaded)
                {
                    if (_workspace.PreferencesProblem is { } problem)
                    {
                        Banner(NoticeKind.Error, problem);
                    }

                    Place(OpenPage());
                }
                else
                {
                    Spinner(label: "Opening your files");
                }
            }
        }

        Toasts(_toasts, ToastCommand);
        Questions();
    }

    public void Dispose()
    {
        _studio.Dispose();
        _workspace.Dispose();
    }

    private Page OpenPage() => _section switch
    {
        Section.Profile => _profile,
        Section.Studio => _studio,
        Section.Tailor => _tailor,
        Section.Applications => _applications,
        _ => _settings,
    };

    [Command]
    private void Open(Section section)
    {
        if (section is Section.Studio && _loaded)
        {
            Edit(null);
        }
        else if (_loaded)
        {
            _section = section;
        }
    }

    // No toast has an action yet. The command is what makes the window render again as one comes and goes.
    [Command]
    private void Toast()
    {
    }
}
