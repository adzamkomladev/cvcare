using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Ports;
using CvCare.Desktop.Applications;
using CvCare.Desktop.Discovery;
using CvCare.Desktop.Look;
using CvCare.Desktop.Profile;
using CvCare.Desktop.Settings;
using CvCare.Desktop.Studio;
using CvCare.Desktop.Tailoring;
using CvCare.Desktop.Templates;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop;

/// <summary>The window: the sections down the side, and the page of the one that is open.</summary>
public sealed partial class CvCareApp : App, IDisposable
{
    private const float Narrow = 760;

    private readonly Workspace _workspace;
    private readonly bool _encrypted;
    private readonly ToastState _toasts = new();
    private readonly ProfilePage _profile;
    private readonly StudioPage _studio;
    private readonly TailorPage _tailor;
    private readonly DiscoverPage _discover;
    private readonly TemplatesPage _templates;
    private readonly ApplicationsPage _applications;
    private readonly SettingsPage _settings;
    private Section _section = Section.Profile;
    private bool _onwards;
    private bool _loaded;

    public CvCareApp(Workspace workspace, DesktopServices services)
    {
        Theme = Palette.For(Appearance.System);
        _workspace = workspace;
        _encrypted = services.Encrypted;
        _profile = new ProfilePage(workspace, _toasts, services.Imports, services.Providers, Open, Configure);
        _studio = new StudioPage(workspace, services, _toasts);
        _tailor = new TailorPage(workspace, services, _toasts, _profile, Edit, Open, Configure);
        _discover = new DiscoverPage(workspace, services, _tailor.Import, Open, Configure, _toasts, OpenJob);
        workspace.ApplicationDeleted += _tailor.Forget;
        _templates = new TemplatesPage(workspace, services.Paper, _toasts, UseTemplate, OpenDesigner);
        _applications = new ApplicationsPage(workspace, _toasts, Edit, Open, _tailor.Resume,
            _tailor.NewApplication, services, _discover.ShowSaved, Configure, _discover.ReviewPlan);
        _settings = new SettingsPage(workspace, services, _toasts, Wear, _tailor.Connected);
    }

    protected override async void Started(UiContext ui)
    {
        _window = ui;
        await _workspace.LoadAsync(CancellationToken.None, _encrypted ? Ready : null);
        if (!_loaded)
        {
            Ready();
        }
    }

    private void Ready()
    {
        _profile.ShowSaved();
        _settings.Loaded();
        _tailor.Connected(_workspace.Preferences.Connection);
        Theme = Palette.For(_workspace.Preferences.Appearance);
        _loaded = true;
    }

    protected override void Render()
    {
        bool narrow = Below(Narrow);
        using (Column().Grow().FillWidth().Fill(Colors.Surface).OnContextMenu(AskMenuCommand))
        {
            TopBar(narrow);
            UpdateNotice();
            ScheduleDiscovery();
            Desk(narrow);
        }

        Toasts(_toasts, ToastCommand);
        Questions();
        UpdateDialog();
        EditingMenu();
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

            using (Column(id: "sheet").Grow().FillWidth().Clip().Fill(Canvas))
            {
                Box(role: Role.Decoration).Fill(Colors.Border).Height(1).FillWidth().KeepSize();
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
        _applications.Stop();
        _discover.Dispose();
        _settings.Dispose();
        _workspace.ApplicationDeleted -= _tailor.Forget;
        _profile.Stop();
        _tailor.Dispose();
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
                Section.Discover => _discover,
                Section.Tailor => _tailor,
                Section.Templates => _templates,
                Section.Applications => _applications,
                _ => _settings,
            });
        }
    }

    private void Go(Section section)
    {
        if (section == Section.Templates)
        {
            _templates.Open(_tailor.SelectedTemplate, _tailor.Preview);
        }

        if (section != Section.Applications)
        {
            _applications.Stop();
        }

        _onwards = section > _section;
        _tailor.Showing = section is Section.Tailor;
        _discover.Showing = section is Section.Discover;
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

    private void UseTemplate(Template template)
    {
        _tailor.UseTemplate(template);
        Go(Section.Tailor);
    }

    private void Configure(Provider provider)
    {
        _settings.Configure(provider);
        Go(Section.Settings);
    }

    // No toast has an action yet. The command is what makes the window render again as one comes and goes.
    [Command]
    private void Toast()
    {
    }
}
