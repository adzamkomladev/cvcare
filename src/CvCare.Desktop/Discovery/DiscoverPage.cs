using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Desktop.Components;
using CvCare.Domain.Common;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage(
    Workspace workspace, DesktopServices services, Func<string, string, bool> import,
    Action<Section> open, Action<Provider> configure) : SectionPage, IDisposable
{
    private readonly TextEditor _query = new() { Multiline = true };
    private readonly TextEditor _focus = new();
    private readonly SelectState _source = new();
    private SelectOption[] _options = [];
    private IReadOnlyList<ApplicationSummary>? _applications;
    private JobApplicationId? _selected;
    private object? _origin;
    private CancellationTokenSource? _work;
    private Findings? _results;
    private string? _problem;
    private bool _saved;
    private bool _editing = true;
    private bool _loading;
    private bool _writing;
    private bool Busy => _work is not null || _loading || _writing;
    private Connection Claude => workspace.Preferences.ForProvider(Provider.Claude);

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
        object origin = _source.Selected == 1 && workspace.Preferences.General is { } general
            ? general : workspace.Profile;
        if (_selected is null && _origin != origin && !Busy)
        {
            _source.Selected = Math.Max(0, _source.Selected);
            Pick();
        }

        if (_applications != workspace.Applications)
        {
            _applications = workspace.Applications;
            _options = [new("Career profile"), new("General CV"),
                .. _applications.Select(a => new SelectOption(a.Title, a.Company))];
            int index = _applications.ToList().FindIndex(a => a.Id == _selected);
            if (_selected is not null && index >= 0)
            {
                _source.Selected = index + 2;
            }
            else if (_selected is not null)
            {
                _source.Selected = 0;
                Pick();
            }
        }

        using (Sheet("brief"))
        {
            Heading("What kind of job would you like?", "Include location, salary or working hours if they matter to you.");
            TextField(_query, "For example, hybrid backend roles near Leeds paying £45,000 or more",
                label: "Job search").Height(92).PadY(10).FillWidth().Disabled(Busy);
            using (Row().Gap(14).Direction(Below(940) ? Axis.Column : Axis.Row))
            {
                using (Column().Gap(6).Width(Below(940) ? null : 205).FillWidth(Below(940)))
                {
                    Text("Start from").Small().Bold();
                    Select(_source, _options, PickCommand, label: "Starting CV").FillWidth().MinHeight(40).Disabled(Busy);
                }

                using (Column().Gap(6).Share(!Below(940)).FillWidth(Below(940)))
                {
                    Text("Career focus").Small().Bold();
                    TextField(_focus, "Roles and skills", label: "Career focus").MinHeight(40).FillWidth().Disabled(Busy);
                }
            }

            Rule();
            string destination = services.Providers.ClaudeGateway?.AbsoluteUri ?? "Anthropic";
            Text($"Only your search and career focus go to {destination} for Claude web search. Edit either field before sending.")
                .Small().Muted().Wrap();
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
                        .Disabled(Busy || string.IsNullOrWhiteSpace(_query.Value));
                }

                Button("Claude settings", SettingsCommand, ButtonKind.Ghost).Disabled(Busy);
            }

            Text($"{Claude.Model} · Up to 3 web searches (about $0.03) plus model token charges.").Small().Muted().Wrap();
        }

        if (_results is not null)
        {
            Button("Previous results", ResultsCommand).AlignSelf(Align.Start).Disabled(Busy);
        }
    }

    [Command]
    private async void Pick()
    {
        _problem = null;
        int index = _source.Selected - 2;
        _selected = null;
        if (index < 0)
        {
            _origin = index == -1 && workspace.Preferences.General is { } general ? general : workspace.Profile;
            _focus.Value = index == -1 && workspace.Preferences.General is { } cv
                ? SearchFocus.From(cv) : SearchFocus.From(workspace.Profile);
            return;
        }

        _loading = true;
        _focus.Value = "";
        try
        {
            _selected = workspace.Applications[index].Id;
            await workspace.OpenAsync(_selected.Value, CancellationToken.None);
            if (workspace.History.Find(_selected) is { } job)
            {
                _focus.Value = SearchFocus.From(job.Cv);
            }
        }
        catch (StorageException error)
        {
            _problem = error.Message;
        }
        finally
        {
            _loading = false;
        }
    }

    [Command]
    private void Settings() => configure(Provider.Claude);

    [Command]
    private void Edit() => (_editing, _saved, _problem) = (true, false, null);

    [Command]
    private void Saved() => (_editing, _saved, _problem) = (false, true, null);

    [Command]
    private void Results() => (_editing, _saved, _problem) = (false, false, null);

    [Command]
    private void Stop() => _work?.Cancel();
}
