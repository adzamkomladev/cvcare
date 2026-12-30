using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class ScheduledDiscoveryTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly SearchSpec Spec = new("Leeds", "Go", CvSource.Profile, null, Provider.ChatGPT, "chosen", "");
    private static SearchPlan Plan => new(Guid.NewGuid(), "Engineering", Spec, 4, 2);

    [Fact]
    public async Task Due_runs_are_serial_reserved_and_deduplicated_across_restarts()
    {
        using TemporaryFolder folder = new();
        Clock clock = new();
        PreferencesStore store = new(folder.Data);
        SearchPlan plan = Plan;
        await store.SaveAsync(new Preferences { Discovery = new DiscoveryState().Put(plan) }, Token);
        using Workspace workspace = new(new ProfileStore(folder.Data), new ApplicationStore(folder.Data), store, clock);
        await workspace.LoadAsync(Token);
        Probe probe = new();
        SettingsProviders providers = new() { Research = probe };
        using SearchSession session = new(workspace, providers);
        Assert.Equal(plan, session.Due());
        var run = session.RunAsync(Spec, plan, true);
        await probe.Started.Task.WaitAsync(Token);
        Assert.Null(session.Due());
        Assert.True(await session.RunAsync(Spec, plan, true) is AiFailure);
        Assert.Equal(1, Assert.Single((await store.LoadAsync(Token)).Discovery.Plans).Attempts);
        probe.Reply.SetResult(new Findings([new Opportunity("Developer", "https://jobs.example.org/1", "Go")], 2, 33, 40, false));
        Assert.True(await run is Findings);
        Assert.Null(session.Due());
        clock.Advance(11);
        using SearchSession reopened = new(workspace, providers);
        Assert.True(await reopened.RunAsync(Spec, reopened.Due(), true) is Findings);
        clock.Advance(4);
        Assert.Null(reopened.Due());
        var data = (await store.LoadAsync(Token)).Discovery;
        Assert.Single(data.Inbox);
        Assert.Equal(1, data.Unread);
        Assert.Equal([0, 1], data.History.Select(h => h.NewJobs));
        Assert.Equal(2, probe.Calls);
        clock.Advance(10);
        Assert.NotNull(reopened.Due());
    }

    [Fact]
    public async Task Manual_success_resets_the_interval_and_permission_errors_pause_only_the_failed_plan()
    {
        using TemporaryFolder folder = new();
        Clock clock = new();
        PreferencesStore store = new(folder.Data);
        SearchPlan plan = Plan;
        using Workspace workspace = new(new ProfileStore(folder.Data), new ApplicationStore(folder.Data), store, clock);
        await workspace.UpdateAsync(p => p with { Discovery = p.Discovery.Put(plan) }, Token);
        Probe probe = new();
        probe.Reply.SetResult(new Findings([], 1, 30, 20, false));
        SettingsProviders providers = new() { Research = probe };
        using SearchSession session = new(workspace, providers);
        Assert.True(await session.RunAsync(Spec, plan, false) is Findings);
        clock.Advance(3);
        Assert.Null(session.Due());
        clock.Advance(1);
        Probe failed = new();
        failed.Reply.SetResult(new AiFailure(AiFailureReason.OutOfCredit, "Plan limit"));
        using SearchSession next = new(workspace, new SettingsProviders { Research = failed });
        Assert.True(await next.RunAsync(Spec, next.Due(), true) is AiFailure);
        Assert.True(Assert.Single(workspace.Preferences.Discovery.Plans).Paused);
        clock.Advance(30);
        Assert.Null(next.Due());
    }

    [Fact]
    public async Task Account_limits_on_a_manual_search_pause_automatic_searches_only_for_that_provider()
    {
        using TemporaryFolder folder = new();
        using Workspace workspace = new(new ProfileStore(folder.Data), new ApplicationStore(folder.Data),
            new PreferencesStore(folder.Data), new Clock());
        SearchPlan api = Plan with { Name = "Separate API billing", Spec = Spec with { Provider = Provider.OpenAI } };
        SearchPlan manual = Plan with { Name = "On demand", Hours = 0 };
        await workspace.UpdateAsync(p => p with { Discovery = p.Discovery.Put(api).Put(manual).Put(Plan) }, Token);
        Probe probe = new();
        probe.Reply.SetResult(new AiFailure(AiFailureReason.OutOfCredit, "Limit reached"));
        using SearchSession session = new(workspace, new SettingsProviders { Research = probe });
        Assert.True(await session.RunAsync(Spec, null, false) is AiFailure);
        Assert.Equal(api, session.Due());
        Assert.True(Assert.Single(workspace.Preferences.Discovery.Plans, p => p.Name == "Engineering").Paused);
        Assert.Contains(manual, workspace.Preferences.Discovery.Plans);
    }

    [Fact]
    public async Task Closing_cancels_the_request_and_cannot_start_another_one()
    {
        using TemporaryFolder folder = new();
        using Workspace workspace = new(new ProfileStore(folder.Data), new ApplicationStore(folder.Data),
            new PreferencesStore(folder.Data), new Clock());
        Probe probe = new();
        using SearchSession session = new(workspace, new SettingsProviders { Research = probe });
        var search = session.RunAsync(Spec, null, false);
        await probe.Started.Task.WaitAsync(Token);
        session.Dispose();
        Assert.True(await search.WaitAsync(Token) is AiFailure);
        Assert.True(await session.RunAsync(Spec, null, false) is AiFailure);
        Assert.Equal(1, probe.Calls);
        Assert.Empty(workspace.Preferences.Discovery.History);
    }

    [Fact]
    public void Manual_paused_and_once_per_launch_are_distinct()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Assert.Null((Plan with { Hours = 0 }).Next(now, false));
        Assert.Null((Plan with { Paused = true }).Next(now, false));
        SearchPlan once = Plan with { Hours = -1 };
        Assert.Equal(now, once.Next(now, false));
        Assert.Null(once.Next(now, true));
        Assert.False((Plan with { Hours = 3 }).Valid);
    }

    [Fact]
    public async Task A_readable_legacy_file_cannot_activate_a_schedule_on_a_protected_account()
    {
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        await store.SaveAsync(new Preferences { Discovery = new DiscoveryState().Put(Plan) }, Token);
        DataFolder encrypted = new(folder.Data.Path, new DocumentCipher(new FakeKeys(Convert.ToBase64String(new byte[32]))));
        var data = await new PreferencesStore(encrypted).LoadAsync(Token);
        Assert.True(Assert.Single(data.Discovery.Plans).Paused);
        await encrypted.Documents.EncryptAsync(Token);
        var reopened = await new PreferencesStore(encrypted).LoadAsync(Token);
        Assert.True(Assert.Single(reopened.Discovery.Plans).Paused);
    }

    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 30, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(int hours) => _now = _now.AddHours(hours);
    }

    private sealed class Probe : IWebResearch
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<DiscoveryResult> Reply { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Calls { get; private set; }
        public Task<DiscoveryResult> SearchAsync(Connection connection, string request, CancellationToken cancellation)
        {
            Calls++;
            Started.TrySetResult();
            return Reply.Task.WaitAsync(cancellation);
        }
    }
}
