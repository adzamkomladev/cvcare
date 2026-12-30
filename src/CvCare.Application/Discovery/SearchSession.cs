using CvCare.Application.Ai;
using CvCare.Application.Ports;

namespace CvCare.Application.Discovery;

/// <summary>One desktop session, driven by the window clock. The next check never replays missed intervals.</summary>
public sealed class SearchSession(Workspace workspace, IProviders providers) : IDisposable
{
    private readonly HashSet<Guid> _ran = [];
    private CancellationTokenSource? _active;
    private bool _closed;
    private bool _storageBlocked;

    public bool Busy => _active is not null;
    public string? Running { get; private set; }
    public string? Warning { get; private set; }
    public DateTimeOffset Now => workspace.UtcNow;
    public DateTimeOffset? Next(SearchPlan plan) => plan.Next(Now, _ran.Contains(plan.Id));

    public SearchPlan? Due()
    {
        if (_closed || Busy || _storageBlocked || workspace.HistoryLoading || workspace.PreferencesProblem is not null)
        {
            return null;
        }

        DateTimeOffset now = Now;
        return workspace.Preferences.Discovery.Plans.FirstOrDefault(p => p.Next(now, _ran.Contains(p.Id)) <= now);
    }

    public void Cancel() => _active?.Cancel();

    public void Dispose()
    {
        _closed = true;
        Cancel();
    }

    public async Task<DiscoveryResult> RunAsync(SearchSpec spec, SearchPlan? plan, bool automatic)
    {
        if (_closed || Busy || automatic && (plan is null || plan != Due() || spec != plan.Spec))
        {
            return new AiFailure(AiFailureReason.Busy, "This search isn't due or a search is already running.");
        }

        DateTimeOffset now = Now;
        using CancellationTokenSource work = new();
        _active = work;
        Running = plan?.Name ?? "One-off search";
        Warning = null;
        try
        {
            if (automatic && plan is not null)
            {
                // Persist before contacting the provider, even if the process closes mid-request.
                await workspace.UpdateAsync(p =>
                {
                    if (!p.Discovery.Plans.Contains(plan))
                    {
                        throw new StorageException("The search changed. Reopen the app to resume automatic searches.");
                    }

                    return p with { Discovery = p.Discovery.Put(plan.Reserve(now)) };
                }, work.Token);
                _ran.Add(plan.Id);
            }

            work.Token.ThrowIfCancellationRequested();
            string? reason = spec.Problem(workspace, providers);
            DiscoveryResult result = reason is null
                ? await providers.ResearchFor(spec.Provider)!.SearchAsync(spec.Connection, spec.Input, work.Token)
                : new AiFailure(AiFailureReason.InvalidRequest, reason);
            work.Token.ThrowIfCancellationRequested();

            Findings? found = result is Findings jobs ? jobs : null;
            if (found is not null && plan is not null)
            {
                _ran.Add(plan.Id);
            }

            bool pause = automatic && result is AiFailure { Reason: not (AiFailureReason.Busy or AiFailureReason.Unreachable) };
            string status = result is AiFailure error ? error.Message : found!.Partial ? "Partial" : "Complete";
            await workspace.UpdateAsync(p => DiscoveryState.Record(p, plan, spec, now, automatic, found, status, pause), work.Token);
            return result;
        }
        catch (OperationCanceledException) when (work.IsCancellationRequested)
        {
            return new AiFailure(AiFailureReason.UnusableAnswer, "Search cancelled. Provider usage may still count.");
        }
        catch (StorageException error)
        {
            _storageBlocked = true;
            Warning = $"Automatic searches stopped until restart. {error.Message}";
            return new AiFailure(AiFailureReason.UnusableAnswer, Warning);
        }
        finally
        {
            Running = null;
            _active = null;
        }
    }
}
