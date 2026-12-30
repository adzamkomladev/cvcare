using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Desktop.Components;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage(
    Workspace workspace, DesktopServices services, Func<string, string, bool> import,
    Action<Section> open, Action<Provider> configure) : SectionPage, IDisposable
{
    private readonly TextEditor _query = new() { Multiline = true };
    private readonly TextEditor _focus = new();
    private CancellationTokenSource? _work;
    private Findings? _results;
    private string? _problem;
    private bool _saved;
    private bool _editing = true;
    private bool _loading;
    private bool _writing;
    private bool Busy => _work is not null || _loading || _writing;

    public void Dispose() => _work?.Cancel();

    protected override void Render()
    {
        using (Content("Discover jobs - CV Care"))
        {
            using (Header(_saved ? "Saved jobs" : "Discover jobs", ""))
            {
                if (!_editing)
                {
                    Button("Edit search", EditCommand).Disabled(Busy);
                }

                if (!_saved)
                {
                    Button($"Saved ({workspace.Preferences.SavedJobs.Count})", SavedCommand).Disabled(Busy);
                }
                else if (_results is not null)
                {
                    Button("Results", ResultsCommand).Disabled(Busy);
                }
            }

            using (Body(_editing ? "search" : _saved ? "saved" : "results", 14))
            {
                if (_problem is not null)
                {
                    Banner(NoticeKind.Warning, _problem);
                }

                if (_editing)
                {
                    SearchForm();
                }
                else
                {
                    Listings();
                }
            }
        }
    }

    private void SearchForm()
    {
        RefreshSources();
        RefreshProviders();
        using (Sheet("brief", 13))
        {
            Heading("What kind of job would you like?", "Include location, salary or working hours if they matter to you.");
            TextField(_query, "For example, hybrid backend roles near Leeds paying £45,000 or more",
                label: "Job search").Height(80).PadY(10).FillWidth().Disabled(Busy);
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
            Text(Disclosure(selected)).Small().Muted().Wrap();
            using (Row().Gap(10).ItemsCenter().WrapItems())
            {
                if (_work is not null)
                {
                    Spinner(label: "Searching");
                    Button("Cancel search", StopCommand);
                }
                else
                {
                    Button(Icons.Search, "Find jobs", SearchCommand, ButtonKind.Primary).Bold().MinHeight(40)
                        .Disabled(Busy || !selected.Valid || string.IsNullOrWhiteSpace(_query.Value));
                }

                Button("Provider settings", SettingsCommand, ButtonKind.Ghost).Disabled(Busy);
            }
        }

        if (_results is not null)
        {
            Button("Previous results", ResultsCommand).AlignSelf(Align.Start).Disabled(Busy);
        }
    }

    [Command]
    private void Edit() => (_editing, _saved, _problem) = (true, false, null);

    [Command]
    private void Saved() => (_editing, _saved, _problem) = (false, true, null);

    [Command]
    private void Results() => (_editing, _saved, _problem) = (false, false, null);

    [Command]
    private void Stop() => _work?.Cancel();
}
