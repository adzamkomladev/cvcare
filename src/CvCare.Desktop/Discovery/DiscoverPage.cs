using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Desktop.Components;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage(
    Workspace workspace, DesktopServices services, Func<VacancyLink, string, bool> import,
    Action<Section> open, Action<Provider> configure, ToastState toasts, Action<ApplicationSummary> visit) : SectionPage, IDisposable
{
    private enum Screen { Search, Results, Plans, Inbox, Saved, History }
    private readonly SearchSession _session = new(workspace, services.Providers);
    private CancellationTokenSource? _work;
    private Findings? _results;
    private string? _problem;
    private Screen _screen;
    private bool _loading;
    private bool _writing;
    private bool Busy => _session.Busy || _work is not null || _loading || _writing;
    private DiscoveryState Data => workspace.Preferences.Discovery;
    private bool Saved => _screen == Screen.Saved;

    public void Dispose()
    {
        _session.Dispose();
        _work?.Cancel();
    }

    protected override void Render()
    {
        using (Content("Discover jobs - CV Care").OnFileDrop(DropCvCommand))
        {
            using (Header("Discover jobs", ""))
            {
                if (_profileEditor)
                {
                    Button("Back", CancelProfileCommand).Disabled(Busy);
                }
                else if (Saved)
                {
                    SavedHeader();
                }

                if (!_profileEditor && _screen == Screen.Results)
                {
                    Button("Edit search", EditResultCommand, ButtonKind.Ghost).Disabled(Busy);
                    Button(_refining ? "Cancel refinement" : "Refine search", ToggleRefinementCommand).Disabled(Busy);
                }
                else if (!_profileEditor && _screen == Screen.Search && _results is not null)
                {
                    Button("Previous results", ShowCommand(Screen.Results));
                }

                if (_screen == Screen.Plans && Data.Plans.Count > 0)
                {
                    Button(Icons.Plus, "New search", NewSearchCommand).Disabled(Busy);
                }

                if (_session.Busy)
                {
                    Button("Cancel search", StopCommand);
                }
            }

            using (Bar())
            using (CurrentUi.TabStrip("Discover views", wrap: true))
            {
                Nav(Screen.Search, "Search");
                Nav(Screen.Plans, "Saved searches", Data.Plans.Count);
                Nav(Screen.Inbox, "Inbox", Data.Unread);
                Nav(Screen.Saved, "Saved jobs", Kept.Active.Length);
                Nav(Screen.History, "History");
            }

            using (Body(_screen.ToString(), 16))
            {
                if (_session.Running is { } name)
                {
                    using (Row().ItemsCenter().Gap(10))
                    {
                        Spinner(label: "Searching");
                        Text($"Searching · {name}").Wrap().Grow();
                    }
                }

                if ((!EditingSchedule || _profileEditor) && (_problem ?? _session.Warning) is { } problem)
                {
                    Banner(NoticeKind.Warning, problem);
                }

                if (_profileEditor)
                {
                    PreferenceEditor();
                    return;
                }
                switch (_screen)
                {
                    case Screen.Search:
                        SearchForm();
                        break;
                    case Screen.Plans:
                        Plans();
                        break;
                    case Screen.History:
                        History();
                        break;
                    default:
                        Listings();
                        break;
                }
            }
        }

        if (_remove is { } plan)
        {
            Confirm("Delete saved search?", Format($"Remove {plan.Name} and its schedule? Jobs in your inbox will stay."),
                "Delete", DeleteCommand, KeepCommand, kind: ButtonKind.Destructive);
        }
    }

    private void Nav(Screen screen, string label, int count = 0)
    {
        bool active = screen == _screen || screen == Screen.Search && _screen == Screen.Results;
        Tab(label, active, ShowCommand(screen), count: count, id: (int)screen)
            .Disabled(_profileEditor || _loading || _writing || _work is not null);
    }

    private IReadOnlyList<Opportunity>? _spotlight;

    internal void ShowSaved(Opportunity job) => Navigate(Screen.Saved, [job]);

    [Command]
    private void Show(Screen screen) => Navigate(screen, null);

    private void Navigate(Screen screen, IReadOnlyList<Opportunity>? spotlight)
    {
        _profileEditor = false;
        _filter.Selected = 0;
        FilterJobs();
        _spotlight = spotlight;
        _screen = screen;
        _visible = 10;
        _comparing = null;
        _showDetails = false;
        CloseActions();
        _problem = null;
        Hide();
        if (screen is Screen.Saved or Screen.Inbox or Screen.Results)
        {
            RestoreRanking(screen);
        }

        if (screen == Screen.Inbox && Data.Unread > 0)
        {
            Change(p => p with { Discovery = p.Discovery with { Unread = 0 } });
        }
    }

    [Command]
    private void Stop()
    {
        _work?.Cancel();
        _session.Cancel();
    }
}
