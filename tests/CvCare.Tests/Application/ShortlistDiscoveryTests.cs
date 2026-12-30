using CvCare.Application;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class ShortlistDiscoveryTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset Now = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Opportunity A = new("Engineer at Acme", "https://jobs.example.org/a", "Closes 2030-01-07.");
    private static readonly Opportunity B = A with { Url = "https://example.org/b" };
    private static readonly Opportunity C = A with { Url = "https://else.example.org/c" };

    [Fact]
    public async Task Group_membership_preference_evidence_and_archive_survive_restart_and_are_reversible()
    {
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        var read = AdvertCheck.Observe(A, "Engineer at Acme\nGo required.", Now);
        Shortlist two = new(new Shortlist([read, B, C]).Link(read, B));
        Shortlist three = new(two.Link(read, C));
        Shortlist preferred = new(three.Prefer(three.Find(B)!));
        Assert.Equal(B.Url, Assert.Single(preferred.Active).Url);
        await store.SaveAsync(new Preferences { SavedJobs = preferred.Archive(preferred.Active[0]) }, Token);
        Shortlist saved = new((await store.LoadAsync(Token)).SavedJobs);
        Assert.Empty(saved.Active);
        Assert.Equal(B.Url, Assert.Single(saved.Archived).Url);
        Assert.Equal(["Go required."], saved.Find(A)!.Check!.Latest!.Requirements);
        Shortlist restored = new(saved.Archive(saved.Find(A)!));
        Shortlist removed = new(restored.Unlink(B, remove: true));
        Assert.True(Shortlist.Valid(removed.All));
        Assert.Single(removed.Active);
        Assert.All(removed.Unlink(A), j => Assert.Null(j.Group));
        Assert.False(Shortlist.Valid([preferred.Active[0]]));
        await Assert.ThrowsAsync<StorageException>(() => store.SaveAsync(new Preferences { SavedJobs = [preferred.Active[0]] }, Token));
    }

    [Fact]
    public void A_separation_applies_across_the_group_even_when_the_preferred_source_changes()
    {
        Shortlist group = new(new Shortlist([A, B, C]).Link(A, B));
        Shortlist kept = new(group.Separate(A, C, true));
        Shortlist preferred = new(kept.Prefer(kept.Find(B)!));
        Assert.True(preferred.AreSeparate(B, C));
        Assert.True(preferred.AreSeparate(C, A));
        var undone = new Shortlist(preferred.Separate(B, C, false));
        Assert.False(undone.AreSeparate(A, C));
        Assert.True(Shortlist.Valid(undone.All));
    }

    [Fact]
    public void Earliest_pending_date_warns_once_and_any_submitted_source_or_archive_suppresses_the_group()
    {
        var read = AdvertCheck.Observe(B, "Engineer at Acme\nCloses 2030-01-03.", Now);
        Shortlist group = new(new Shortlist([A, read]).Link(A, read));
        DateOnly today = new(2030, 1, 1);
        Assert.Equal(today.AddDays(2), Assert.Single(AttentionList.Build([], group.All, today).Items).On);
        var applied = JobApplication.Start(new("Advert") { Source = new(A.Url) }, Sample.Brief, Sample.Cv, Now)
            .MoveTo(ApplicationStatus.Applied, Now);
        Assert.Empty(AttentionList.Build([ApplicationSummary.From(applied)], group.All, today).Items);
        Assert.Empty(AttentionList.Build([], group.Archive(group.Active[0]), today).Items);
        Assert.Equal(2, AttentionList.Build([], group.Unlink(A), today).Items.Count);
    }

    [Fact]
    public void One_hundred_labelled_pairs_include_ambiguous_reposts_and_conflicting_seniority_location_employer_and_reference()
    {
        const string detail = "Experience with Go services required.\nProficient in distributed tracing.";
        int matches = 0;
        int missed = 0;
        for (int i = 0; i < 100; i++)
        {
            int kind = i % 10;
            var title = $"Engineer at Acme{i}";
            var other = kind switch { 4 => "Senior " + title, 5 => "Engineer at NewCo", _ => title };
            string id = kind is 1 or 2 or 7 or 8 or 9 ? "" : $"Job ID: JR-{i}";
            string text = $"{title}\nLocation: Leeds\n{id}\n{detail}";
            string b = $"{other}\nLocation: {(kind == 3 ? "York" : "Leeds")}\n{(kind == 6 ? "Job ID: OTHER123" : id)}\n"
                + (kind is 2 or 7 or 9 ? "General engineering." : detail);
            var source = AdvertCheck.Observe(A with { Title = title }, text, Now);
            var copy = kind == 8 ? B with { Title = other } : AdvertCheck.Observe(B with { Title = other }, b, Now);
            Shortlist list = new([source, copy]);
            bool same = kind <= 2;
            if (list.Suggest(source) is { } candidate)
            {
                Assert.True(same);
                matches++;
                var ignored = new Shortlist(list.Separate(source, candidate, true));
                Assert.Null(ignored.Suggest(copy));
                Assert.NotNull(new Shortlist(ignored.Separate(copy, source, false)).Suggest(copy));
            }
            else if (same)
            {
                missed++;
            }
        }
        Assert.Equal(20, matches);
        Assert.Equal(10, missed);
    }

    [Fact]
    public async Task A_cancelled_batch_commits_only_finished_jobs_and_does_not_replay_on_restart()
    {
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        await store.SaveAsync(new Preferences { SavedJobs = [A, B, C] }, Token);
        using Workspace workspace = new(new ProfileStore(folder.Data), new ApplicationStore(folder.Data), store, TimeProvider.System);
        await workspace.LoadAsync(Token);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        Probe reader = new(stop);
        AdvertBatch batch = new(workspace, reader);
        var list = workspace.Preferences.SavedJobs;
        await batch.RunAsync([.. list, A, B, C], _ => Assert.Fail(), Token);
        await batch.RunAsync([A], _ => Assert.Fail(), Token);
        Assert.Equal(0, reader.Reads);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            batch.RunAsync(list, done => Assert.Equal(1, done), stop.Token));
        var saved = (await store.LoadAsync(Token)).SavedJobs;
        Assert.Equal(CheckState.Blocked, saved[0].Check!.State);
        Assert.Null(saved[1].Check);
        Assert.Null(saved[2].Check);
        Assert.Equal(2, reader.Reads);
    }

    private sealed class Probe(CancellationTokenSource stop) : IAdvertReader
    {
        public int Reads { get; private set; }

        public Task<ReadResult> FetchAsync(string address, CancellationToken cancellation)
        {
            if (++Reads == 2)
            {
                stop.Cancel();
            }
            return Task.FromResult<ReadResult>(new ReadFailure("blocked") { Reason = CheckState.Blocked });
        }
    }
}
