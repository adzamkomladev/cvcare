using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Desktop.Look;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private SearchPlan? _remove;
    private bool _watchesOnly;

    private void Plans()
    {
        using (Row().Gap(10).ItemsCenter().WrapItems())
        {
            Text("Saved searches").AsHeading().Grow();
            Button("New search", NewSearchCommand).Disabled(Busy);
        }

        if (Data.Plans.Count == 0)
        {
            using (Empty(Icons.Search, "No searches saved", "Choose a CV and provider, then select Save search."))
            {
            }
        }

        int watches = Data.Plans.Count(p => p.Spec.Employer.Length > 0);
        if (watches > 0)
        {
            Checkbox($"Employer watches only ({watches})", _watchesOnly, WatchesCommand);
        }

        foreach (var plan in Data.Plans.Where(p => watches == 0 || !_watchesOnly || p.Spec.Employer.Length > 0))
        {
            using (Sheet(plan.Id.ToString(), 10))
            {
                Heading(plan.Name, $"{plan.Spec.Provider} · {plan.Spec.Model} · {SourceName(plan.Spec)}");
                if (plan.Spec.Explore)
                {
                    Text("Alternative careers").Small().Bold().Wrap();
                }
                else if (plan.Spec.Employer.Length > 0)
                {
                    Text($"Watching {plan.Spec.Employer}").Small().Bold().Wrap();
                }
                else if (plan.Spec.Reference.Length > 0)
                {
                    Text($"Similar to · {plan.Spec.Reference}").Small().Bold().Wrap();
                }

                Text(plan.Spec.Query).Wrap();
                if (plan.Spec.Focus.Length > 0)
                {
                    Text(plan.Spec.Focus).Small().Muted().Wrap();
                }

                Text(ScheduleStatus(plan)).Small().Bold().Wrap();
                using (Row().Gap(8).WrapItems())
                {
                    Button("Run now", RunNowCommand(plan), ButtonKind.Primary, label: $"Run {plan.Name}").Disabled(Busy);
                    Button("Edit", EditPlanCommand(plan), label: $"Edit {plan.Name}").Disabled(Busy);
                    if (plan.Hours != 0)
                    {
                        string toggle = plan.Paused ? "Resume" : "Pause";
                        Button(toggle, PauseCommand(plan), label: $"{toggle} {plan.Name}").Disabled(Busy);
                    }

                    Button("Delete", RemoveCommand(plan), ButtonKind.Ghost, label: $"Delete {plan.Name}").Disabled(Busy);
                }
            }
        }
    }

    [Command]
    private void Watches() => _watchesOnly = !_watchesOnly;

    private string SourceName(SearchSpec spec) => spec.Source switch
    {
        CvSource.Profile => "Career profile",
        CvSource.General => "General CV",
        CvSource.Imported => "Imported CV",
        _ => workspace.Applications.FirstOrDefault(a => a.Id == spec.ApplicationId) is { } job
            ? $"{job.Title} · {job.Company} ({spec.Source})" : "CV unavailable",
    };

    private string ScheduleStatus(SearchPlan plan)
    {
        if (plan.Hours == 0)
        {
            return "Manual only";
        }

        string next = plan.Paused ? "Paused" : _session.Next(plan) is not { } due ? "Next launch"
            : due <= _session.Now ? "Due now" : $"Next {due.ToLocalTime():ddd HH:mm}";
        return $"{Frequency(plan.Hours)} · {next} · {plan.Used(_session.Now)} of {plan.DailyLimit} automatic runs today (UTC)";
    }

    private void History()
    {
        Heading("Search history", "The last 50 runs on this workspace. Usage comes from your provider.");
        if (Data.History.Count == 0)
        {
            Text("No searches yet.").Muted();
            return;
        }

        using (Sheet("log", 12))
        {
            foreach ((int index, var run) in Data.History.Index())
            {
                if (index != 0)
                {
                    Rule();
                }

                using (Column(id: index).Gap(5))
                {
                    Text($"{run.Name} · {run.Started.ToLocalTime():dd MMM HH:mm}").Bold().Wrap();
                    Text($"{run.Provider} · {(run.Automatic ? "Automatic" : "Manual")} · {run.Outcome}").Wrap();
                    Text($"{run.NewJobs} new jobs · {run.Searches} web calls · {run.InputTokens} input and {run.OutputTokens} output tokens")
                        .Small().Muted().Wrap();
                }
            }
        }
    }

    [Command]
    private void Remove(SearchPlan plan) => _remove = plan;

    [Command]
    private void Keep() => _remove = null;

    [Command]
    private async void Delete()
    {
        if (_remove is { } plan)
        {
            _remove = null;
            await WritePlansAsync(data => data with { Plans = [.. data.Plans.Where(p => p.Id != plan.Id)] });
            if (_draft?.Id == plan.Id)
            {
                _draft = null;
                _savingPlan = false;
            }
        }
    }

    [Command]
    private async void Pause(SearchPlan plan) =>
        await WritePlansAsync(data => data.Put(plan with { Paused = !plan.Paused }));

    private async Task<bool> WritePlansAsync(Func<DiscoveryState, DiscoveryState> change)
    {
        _writing = true;
        _problem = null;
        try
        {
            await workspace.UpdateAsync(p => p with { Discovery = change(p.Discovery) }, CancellationToken.None);
            NextPoll = 0;
            return true;
        }
        catch (StorageException error)
        {
            _problem = error.Message;
            return false;
        }
        finally
        {
            _writing = false;
        }
    }
}
