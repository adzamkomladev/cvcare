using CvCare.Application.Ai;
using CvCare.Application.Discovery;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private SearchPlan? _resultPlan;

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
    public bool Polling => !Busy && _session.Warning is null && !workspace.HistoryLoading
        && Data.Plans.Any(p => _session.Next(p) is not null);

    private SearchSpec CurrentSpec()
    {
        Connection connection = SelectedConnection;
        CvSource source = Imported ? CvSource.Imported : _selected.HasValue ? _edited ? CvSource.Edition : CvSource.Tailored
            : _source.Selected == 1 ? CvSource.General : CvSource.Profile;
        string gateway = connection.Provider == Provider.Claude ? services.Providers.ClaudeGateway?.AbsoluteUri ?? "" : "";
        return new SearchSpec(Query, _focus.Value.Trim(), source, _selected,
            connection.Provider, connection.Model, gateway)
        {
            Employer = _kind == SearchKind.Employer ? _employer.Value.Trim() : "",
            Explore = _kind == SearchKind.Careers,
            Reference = _kind == SearchKind.Similar ? _reference : "",
            ExcludedLink = _kind == SearchKind.Similar ? _excludedLink : "",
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
        else if (Data.Unread > before)
        {
            toasts.Show($"{Data.Unread - before} new in Discover · {plan.Name}", NoticeKind.Success);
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
            _problem = "Check your provider settings and keep both search fields under 4,000 characters combined.";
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
                await RankSearchAsync(spec, file);
                Show(Screen.Results);
                break;
            case AiFailure failure:
                _problem = failure.Message;
                break;
        }
    }
}
