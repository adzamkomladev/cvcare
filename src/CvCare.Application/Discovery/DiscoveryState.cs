using CvCare.Application.Ai;
using CvCare.Application.Ports;
using CvCare.Domain.Jobs;

namespace CvCare.Application.Discovery;

public sealed record SearchRun(DateTimeOffset Started, string Name, Provider Provider, bool Automatic,
    string Outcome, int NewJobs, int Searches, int InputTokens, int OutputTokens);

public sealed record DiscoveryState
{
    public IReadOnlyList<SearchPlan> Plans { get; init; } = [];
    public IReadOnlyList<SearchRun> History { get; init; } = [];
    public IReadOnlyList<Opportunity> Inbox { get; init; } = [];
    public IReadOnlyList<string> Seen { get; init; } = [];
    public int Unread { get; init; }
    public IReadOnlyList<string> Deprioritised { get; init; } = [];

    public DiscoveryState PreferLess(string term) => this with
    {
        Deprioritised = [term, .. Deprioritised.Where(t => !string.Equals(t, term, StringComparison.OrdinalIgnoreCase)).Take(19)],
    };

    public DiscoveryState ForgetPreference(string term) => this with
    {
        Deprioritised = [.. Deprioritised.Where(t => !string.Equals(t, term, StringComparison.OrdinalIgnoreCase))],
    };

    public bool Valid => Plans.Count <= 25 && Plans.All(p => p is { Valid: true })
        && Plans.DistinctBy(p => p.Id).Count() == Plans.Count
        && Plans.DistinctBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Count() == Plans.Count
        && Deprioritised.Count <= 20 && Deprioritised.All(t => t is { Length: > 0 and <= 48 }
            && t.Any(char.IsLetter) && !t.Any(char.IsControl))
        && Deprioritised.Distinct(StringComparer.OrdinalIgnoreCase).Count() == Deprioritised.Count
        && History.Count <= 50 && History.All(r => r is not null && Enum.IsDefined(r.Provider)
            && r.Name.Length <= 64 && r.Outcome.Length <= 500)
        && Inbox.Count <= 100 && Inbox.All(j => j is { Usable: true })
        && Inbox.DistinctBy(j => j.Identity).Count() == Inbox.Count && Unread >= 0 && Unread <= Inbox.Count
        && Seen.Count <= 500 && Seen.All(id => id is { Length: > 0 and <= 8192 });

    public DiscoveryState Put(SearchPlan plan) => this with
    {
        Plans = [plan, .. Plans.Where(p => p.Id != plan.Id)],
    };

    public DiscoveryState PauseAll(Provider? provider = null, string? gateway = null) => this with
    {
        Plans = [.. Plans.Select(p => p.Hours != 0 && (provider is null || p.Spec.Provider == provider)
            && (gateway is null || p.Spec.Gateway == gateway) ? p with { Paused = true } : p)],
    };

    public static Preferences Record(Preferences preferences, SearchPlan? plan, SearchSpec spec,
        DateTimeOffset now, bool automatic, Findings? found, AiFailure? failure,
        Func<string, bool>? tracked = null)
    {
        DiscoveryState state = preferences.Discovery;
        string outcome = failure?.Message ?? (found!.Partial ? "Partial" : "Complete");
        bool pause = automatic && failure is { Reason: not (AiFailureReason.Busy or AiFailureReason.Unreachable) };
        if (failure is { Reason: AiFailureReason.OutOfCredit or AiFailureReason.MissingKey })
        {
            state = state.PauseAll(spec.Provider, spec.Gateway);
        }

        HashSet<string> previous = [.. state.Seen, .. preferences.DismissedJobs,
            .. preferences.SavedJobs.Select(job => job.Identity), .. state.Inbox.Select(job => job.Identity)];
        Opportunity[] fresh = found is null ? [] : [.. found.Jobs.Where(job =>
            previous.Add(job.Identity) && tracked?.Invoke(job.Identity) != true)];
        if (plan is not null && state.Plans.FirstOrDefault(p => p.Id == plan.Id && p.Spec == spec) is { } current)
        {
            state = state.Put(current with
            {
                LastRun = found is not null ? now : current.LastRun,
                Paused = current.Paused || pause,
            });
        }

        SearchRun run = new(now, plan?.Name ?? "One-off search", spec.Provider, automatic, outcome,
            fresh.Length, found?.Searches ?? 0, found?.InputTokens ?? 0, found?.OutputTokens ?? 0);
        return preferences with
        {
            Discovery = state with
            {
                History = [run, .. state.History.Take(49)],
                Inbox = plan is null ? state.Inbox : [.. fresh, .. state.Inbox.Take(100 - fresh.Length)],
                Unread = !automatic ? state.Unread : Math.Min(100, state.Unread + fresh.Length),
                Seen = plan is null ? state.Seen : [.. fresh.Select(job => job.Identity), .. state.Seen.Take(500 - fresh.Length)],
            },
        };
    }
}
