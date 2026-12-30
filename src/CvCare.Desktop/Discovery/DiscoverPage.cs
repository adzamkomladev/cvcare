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
    private readonly TextEditor _query = new() { Multiline = true };
    private readonly TextEditor _focus = new();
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
                if (_screen == Screen.Results)
                {
                    Button("Edit search", EditResultCommand).Disabled(Busy);
                }
                else if (_screen == Screen.Search && _results is not null)
                {
                    Button("Previous results", ShowCommand(Screen.Results));
                }

                if (_session.Busy)
                {
                    Button("Cancel search", StopCommand);
                }
            }

            using (Body(_screen.ToString(), 14))
            {
                using (Row().ItemsCenter().WrapItems(Wrapping.Balanced).Gap(6))
                {
                    Nav(Screen.Search, "Search");
                    Nav(Screen.Plans, $"Saved searches ({Data.Plans.Count})");
                    Nav(Screen.Inbox, Data.Unread > 0 ? $"Inbox ({Data.Unread} new)" : "Inbox");
                    Nav(Screen.Saved, $"Saved jobs ({workspace.Preferences.SavedJobs.Count})");
                    Nav(Screen.History, "History");
                }

                if (_session.Running is { } name)
                {
                    using (Row().ItemsCenter().Gap(10))
                    {
                        Spinner(label: "Searching");
                        Text($"Searching · {name}").Wrap().Grow();
                    }
                }

                if ((_problem ?? _session.Warning) is { } problem)
                {
                    Banner(NoticeKind.Warning, problem);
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

    private void Nav(Screen screen, string label)
    {
        bool active = screen == _screen || screen == Screen.Search && _screen == Screen.Results;
        Button(label, ShowCommand(screen), active ? ButtonKind.Standard : ButtonKind.Ghost, id: (int)screen)
            .Bold(active).Disabled(_loading || _writing || _work is not null);
    }

    private void SearchForm()
    {
        RefreshSources();
        RefreshProviders();
        using (Sheet("brief", 9))
        {
            Intent();
            TextField(_query, _kind == SearchKind.Roles ? "For example, hybrid backend roles near Leeds" : Query,
                label: "Job search").Height(Below(700) ? 80 : 60).PadY(8).FillWidth().Disabled(Busy);
            using (Row().Gap(14).Direction(Below(940) ? Axis.Column : Axis.Row))
            {
                CvPicker();
                ProviderPicker();
            }

            using (Column().Gap(6).FillWidth())
            {
                Text("Career focus").Small().Bold();
                TextField(_focus, "Roles and skills", label: "Career focus").MinHeight(40).FillWidth().Disabled(Busy);
            }

            Rule();
            if (_available.Length == 0)
            {
                Banner(NoticeKind.Warning, "No web search provider is available.");
                return;
            }

            Connection selected = SelectedConnection;
            Disclosure(selected);
            if (!selected.Valid && _savingPlan)
            {
                Button("Provider settings", SettingsCommand).AlignSelf(Align.Start).Disabled(Busy);
            }
            bool ready = !Busy && selected.Valid && Query.Length > 0
                && (_kind != SearchKind.Employer || !string.IsNullOrWhiteSpace(_employer.Value));
            if (_savingPlan)
            {
                ScheduleEditor(ready);
            }
            else
            {
                using (Row().Gap(10).ItemsCenter().WrapItems())
                {
                    Button(Icons.Search, "Find jobs", SearchCommand, ButtonKind.Primary).Bold().MinHeight(40).Disabled(!ready);
                    Button("Save search", BeginSaveCommand).Disabled(!ready);
                    Button("Provider settings", SettingsCommand, ButtonKind.Ghost).Disabled(Busy);
                }
            }
        }
    }

    private IReadOnlyList<Opportunity>? _spotlight;

    internal void ShowSaved(Opportunity job) => Navigate(Screen.Saved, [job]);

    [Command]
    private void Show(Screen screen) => Navigate(screen, null);

    private void Navigate(Screen screen, IReadOnlyList<Opportunity>? spotlight)
    {
        _spotlight = spotlight;
        _screen = screen;
        _visible = 10;
        _comparing = null;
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
