using CvCare.Application;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Desktop.Components;
using CvCare.Domain.Applications;

namespace CvCare.Desktop.Applications;

internal sealed partial class OutcomesPage(Workspace workspace, Action leave, Action<string> visit, Action<SearchPlan> edit)
    : SectionPage
{
    private static readonly SelectOption[] Periods = [new("Last 90 days"), new("Last 30 days"), new("Last year"), new("All dates")];
    private static readonly SelectOption[] States = [new("All statuses"), .. Enum.GetNames<ApplicationStatus>().Skip(1)
        .Select(s => new SelectOption(s))];
    private readonly SelectState _period = new();
    private readonly SelectState _status = new();
    private readonly TextEditor _employer = new();
    private readonly TextEditor _search = new();
    private IReadOnlyList<ApplicationSummary>? _items;
    private IReadOnlyList<SearchPlan>? _plans;
    private OutcomeReport _report = null!;
    private OutcomeGroup? _selection;
    private int _visible;
    private DateOnly _today;
    private int _missing;
    private int _read;
    private bool _attempted;
    private CancellationTokenSource? _loading;

    public void Stop() => _loading?.Cancel();

    protected override void Render()
    {
        if (_items != workspace.Applications || _plans != workspace.Preferences.Discovery.Plans
            || _today != DateOnly.FromDateTime(workspace.LocalNow.DateTime))
        {
            Refresh();
        }

        using (Content("Application outcomes - CV Care"))
        {
            using (Header(_selection?.Name ?? "Outcomes", "By date applied · Only recorded statuses count.", BackCommand))
            {
                if (_selection?.PlanId is { } id && _plans?.FirstOrDefault(p => p.Id == id) is { } plan)
                {
                    Button("Review search", ReviewCommand(plan), ButtonKind.Primary);
                }
            }

            using (Body(_selection is null ? "outcomes" : "records", 16))
            {
                if (_selection is { } selected)
                {
                    Records(selected);
                }
                else
                {
                    Filters();
                    Missing();
                    Results();
                }
            }
        }
    }

    private void Filters()
    {
        using (Row().Gap(10).WrapItems().ItemsCenter())
        {
            Select(_period, Periods, RefreshCommand, label: "Applied period").MinWidth(150).MinHeight(38);
            Select(_status, States, RefreshCommand, label: "Current status").MinWidth(150).MinHeight(38);
            SearchField(_search, "Search name").MinWidth(150).Grow().MinHeight(38).OnChange(RefreshCommand);
            SearchField(_employer, "Employer").MinWidth(150).Grow().MinHeight(38).OnChange(RefreshCommand);
        }
    }

    private void Missing()
    {
        if (workspace.ApplicationProblems.Count > 0)
        {
            Text($"{workspace.ApplicationProblems.Count} unreadable files excluded. See Applications for details.")
                .TextColor(Colors.Warning).Wrap();
        }

        if (_missing == 0)
        {
            return;
        }

        using (Row().Gap(10).WrapItems().ItemsCenter())
        {
            if (_loading is not null)
            {
                Text($"Reading older applications · {_read} of {_missing}").Grow().Wrap();
                Button("Cancel", CancelCommand);
            }
            else
            {
                Text($"{_missing} older or unreadable applications excluded. Read them locally for this session.")
                    .Grow().Wrap();
                Button(_attempted ? "Retry reading" : "Read older records", ReadCommand);
            }
        }
    }

    [Command]
    private void Refresh()
    {
        _selection = null;
        _visible = 30;
        _items = workspace.Applications;
        _plans = workspace.Preferences.Discovery.Plans;
        _today = DateOnly.FromDateTime(workspace.LocalNow.DateTime);
        _missing = _items.Count(i => i.Status != ApplicationStatus.Draft && i.Outcome is null);
        int days = _period.Selected switch { 0 => 90, 1 => 30, 2 => 365, _ => 0 };
        _report = OutcomeReport.Build(_items.Select(i => i.Entry).OfType<OutcomeEntry>(), _today, days,
            _employer.Value, _search.Value, _status.Selected == 0 ? null : (ApplicationStatus)_status.Selected,
            _plans.ToDictionary(p => p.Id, p => p.Name));
    }

    [Command]
    private void Back()
    {
        if (_selection is null)
        {
            Stop();
            leave();
        }
        else
        {
            _selection = null;
        }
    }

    [Command]
    private void Cancel() => Stop();

    [Command]
    private async void Read()
    {
        using CancellationTokenSource read = new();
        _loading = read;
        _attempted = true;
        _read = 0;
        try
        {
            await workspace.ReadOutcomesAsync(count => _read = count, read.Token);
        }
        catch (OperationCanceledException) { }
        finally
        {
            _loading = null;
            Refresh();
        }
    }

    [Command]
    private void Review(SearchPlan plan) => edit(plan);
}
