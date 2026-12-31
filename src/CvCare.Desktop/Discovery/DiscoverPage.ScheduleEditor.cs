using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private static readonly int[] Hours = [0, -1, 1, 2, 4, 6, 8, 12, 24];
    private static readonly SelectOption[] Intervals = [.. Hours.Select(h => new SelectOption(Frequency(h)))];
    private static readonly SelectOption[] Limits = [.. Enumerable.Range(1, 24).Select(i => new SelectOption($"{i}"))];
    private readonly SelectState _interval = new();
    private readonly SelectState _limit = new();
    private readonly TextEditor _name = new();
    private SearchPlan? _draft;
    private bool _savingPlan;

    private static string Frequency(int hours) => hours switch
    {
        0 => "Manual only",
        -1 => "When CV Care opens",
        1 => "Hourly",
        24 => "Daily",
        _ => $"Every {hours} hours",
    };

    private void ScheduleEditor(bool ready)
    {
        Text("Search name").Small().Bold();
        TextField(_name, "For example, Leeds platform roles", label: "Search name", id: "plan-name")
            .MinHeight(38).FillWidth().Disabled(Busy);
        bool scheduled = _interval.Selected > 0;
        using (Row().Gap(12).Direction(Below(900) ? Axis.Column : Axis.Row))
        {
            using (Column().Gap(6).Share(!Below(900)).FillWidth(Below(900)))
            {
                Text("Frequency").Small().Bold();
                Select(_interval, Intervals, TimingCommand, label: "Frequency").FillWidth().MinHeight(38).Disabled(Busy);
            }

            if (scheduled)
            {
                using (Column().Gap(6).Share(!Below(900)).FillWidth(Below(900)))
                {
                    Text("Daily run limit (UTC)").Small().Bold().Wrap();
                    Select(_limit, Limits, TimingCommand, label: "Daily limit").FillWidth().MinHeight(38).Disabled(Busy);
                }
            }
        }

        Text(scheduled
            ? "Runs only while CV Care is open and may start immediately. Each run shares the saved criteria above. Manual runs are extra."
            : "Saves your choices and the exact text above. You decide when to run it.").Small().Muted().Wrap();
        using (Row().Gap(8).WrapItems())
        {
            Button(scheduled ? "Save and enable" : "Save changes", StorePlanCommand, ButtonKind.Primary)
                .Disabled(!ready || string.IsNullOrWhiteSpace(_name.Value));
            Button("Cancel", CancelSaveCommand).Disabled(Busy);
        }
    }

    internal void ReviewPlan(SearchPlan plan)
    {
        if (Busy || _savingPlan)
        {
            toasts.Show("Finish your current search or edit before reviewing another search.", NoticeKind.Warning);
            return;
        }

        open(Section.Discover);
        EditPlan(plan);
    }

    [Command] private void Timing() { }

    [Command]
    private void BeginSave()
    {
        _draft = null;
        _name.Value = SearchMode == SearchKind.Employer ? _employer.Value.Trim() : "";
        _interval.Selected = 0;
        _limit.Selected = 5;
        _savingPlan = true;
        Focus("plan-name");
    }

    [Command]
    private void CancelSave()
    {
        _problem = null;
        _savingPlan = false;
        _draft = null;
    }

    [Command]
    private void NewSearch()
    {
        CancelSave();
        _sharedConditions = _query.Value = "";
        _employer.Value = _reference = _excludedLink = "";
        SearchMode = SearchKind.Roles;
        _chosen = null;
        _default = null;
        _source.Selected = 0;
        _selected = null;
        _origin = null;
        _edited = false;
        Show(Screen.Search);
    }

    [Command]
    private async void EditPlan(SearchPlan plan) => await RestoreAsync(plan.Spec, plan);

    private async Task RestoreAsync(SearchSpec spec, SearchPlan? plan = null)
    {
        NewSearch();
        RefreshSources();
        RefreshProviders();
        if (_available.Length == 0)
        {
            return;
        }

        SetIntent(spec);
        int choice = Array.IndexOf(_available, spec.Provider);
        if (choice >= 0)
        {
            _provider.Selected = choice;
            ChooseProvider();
        }

        if (spec.ApplicationId is { } id)
        {
            int index = workspace.Applications.ToList().FindIndex(a => a.Id == id);
            _source.Selected = index >= 0 ? index + FirstJob : 0;
        }
        else
        {
            _source.Selected = spec.Source == CvSource.General && _general is not null ? 1 : 0;
        }

        if (spec.Source == CvSource.Imported)
        {
            LocalCv? file = plan is null && _lastSearch?.Source == CvSource.Imported ? _lastFile : null;
            UseFile(file?.Name ?? "Imported CV", spec.Focus);
            _chosenFile = file;
        }
        await SelectSourceAsync();
        _edited = spec.Source == CvSource.Edition && Application?.Edition is not null;
        _sharedConditions = choice < 0 ? "" : spec.SharedConditions;
        _query.Value = spec.Query;
        _focus.Value = spec.Focus;
        if (plan is not null)
        {
            _draft = plan;
            _savingPlan = true;
            _name.Value = plan.Name;
            _interval.Selected = Array.IndexOf(Hours, plan.Hours);
            _limit.Selected = plan.DailyLimit - 1;
        }
        if (spec != CurrentSpec())
        {
            _problem = "The saved CV, model or provider changed. Review your choices and career focus before saving.";
        }
    }

    [Command]
    private async void StorePlan()
    {
        SearchSpec spec = CurrentSpec();
        string name = _name.Value.Trim();
        var plan = new SearchPlan(_draft?.Id ?? Guid.NewGuid(), name, spec, Hours[_interval.Selected], _limit.Selected + 1);
        if (!plan.Valid || Data.Plans.Any(p => p.Id != plan.Id && string.Equals(name, p.Name, StringComparison.OrdinalIgnoreCase)))
        {
            PlanWarning(spec.Valid ? "Give this search a unique name up to 64 characters."
                : "Check your provider and keep the full request under 4,000 characters, including shared conditions.");
            return;
        }

        if (_draft is null && Data.Plans.Count >= 25)
        {
            PlanWarning("Remove a saved search before adding another. You can keep up to 25.");
            return;
        }

        if (Data.Plans.FirstOrDefault(p => p.Id == plan.Id) is { } old)
        {
            plan = old with { Name = name, Spec = spec, Hours = plan.Hours, DailyLimit = plan.DailyLimit, Paused = false };
        }

        if (await WritePlansAsync(data => data.Put(plan)))
        {
            CancelSave();
            Show(Screen.Plans);
        }
        else
        {
            ScrollIntoView("plan-warning");
        }
    }
}
