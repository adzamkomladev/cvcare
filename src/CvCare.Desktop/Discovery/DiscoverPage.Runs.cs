using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private SearchPlan? _resultPlan;
    private int? _matchesToast;

    // Discover already shows the new count in its Inbox tab. Keep notifications clear of the form.
    internal bool Showing
    {
        get;
        set
        {
            field = value;
            if (value)
            {
                ClearMatchesToast();
            }
        }
    }

    private void ClearMatchesToast()
    {
        if (_matchesToast is { } id)
        {
            toasts.Dismiss(id);
            _matchesToast = null;
        }
    }

    [Command]
    private async void EditResult()
    {
        if (Data.Plans.FirstOrDefault(p => p.Id == _resultPlan?.Id) is { } plan)
        {
            await RestoreAsync(plan.Spec, plan);
        }
        else if (_lastSearch is { } spec)
        {
            await RestoreAsync(spec);
        }
    }

    public double NextPoll { get; private set; }
    internal bool HasSchedule => Data.Plans.Any(p => _session.Next(p) is not null);
    public bool Polling => !Busy && _session.Warning is null && !workspace.HistoryLoading && HasSchedule;

    private SearchSpec CurrentSpec()
    {
        Connection connection = SelectedConnection;
        CvSource source = Imported ? CvSource.Imported : _selected.HasValue ? _edited ? CvSource.Edition : CvSource.Tailored
            : _source.Selected == 1 ? CvSource.General : CvSource.Profile;
        string gateway = connection.Provider == Provider.Claude ? services.Providers.ClaudeGateway?.AbsoluteUri ?? "" : "";
        return new SearchSpec(Query, _focus.Value.Trim(), source, _selected,
            connection.Provider, connection.Model, gateway)
        {
            SharedConditions = _sharedConditions,
            Employer = SearchMode == SearchKind.Employer ? _employer.Value.Trim() : "",
            Explore = SearchMode == SearchKind.Careers,
            Reference = SearchMode == SearchKind.Similar ? _reference : "",
            ExcludedLink = SearchMode == SearchKind.Similar ? _excludedLink : "",
        };
    }

    // Invoked only by the running window. A delayed check looks at wall time once, including after sleep.
    internal async Task PollAsync(double now)
    {
        NextPoll = now + 30;
        if (!Polling || _session.Due() is not { } plan)
        {
            return;
        }

        int before = Data.Unread;
        DiscoveryResult result = await _session.RunAsync(plan.Spec, plan, true);
        if (result is AiFailure failure)
        {
            toasts.Show($"{plan.Name} · {failure.Message}", NoticeKind.Warning);
        }
        else if (!Showing && Data.Unread > before)
        {
            ClearMatchesToast();
            _matchesToast = toasts.Show($"{Data.Unread - before} new in Discover · {plan.Name}", NoticeKind.Success);
        }

        if (_session.Due() is not null)
        {
            NextPoll = 0;
        }
    }

    [Command]
    private void Search()
    {
        var spec = CurrentSpec();
        Run(spec, Data.Plans.FirstOrDefault(p => p.Spec == spec), Imported ? _chosenFile : null);
    }

    [Command]
    private void RunNow(SearchPlan plan) => Run(plan.Spec, plan);

    private async void Run(SearchSpec spec, SearchPlan? plan, LocalCv? file = null)
    {
        if (Busy)
        {
            return;
        }

        _problem = null;
        if (!spec.Valid)
        {
            _problem = "Check your provider settings and keep the entire search under 4,000 characters, including shared conditions.";
            return;
        }

        switch (await _session.RunAsync(spec, plan, false))
        {
            case Findings found:
                _resultPlan = plan;
                _lastSearch = spec;
                _lastFile = file;
                _refining = false;
                _followUp.Value = "";
                _results = found;
                _dismissed = null;
                _listed = null;
                Show(Screen.Results);
                break;
            case AiFailure failure:
                _problem = failure.Message;
                break;
        }
    }
}
