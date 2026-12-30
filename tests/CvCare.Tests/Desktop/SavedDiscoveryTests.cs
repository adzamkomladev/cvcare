using CvCare.Application.Ai;
using CvCare.Application.Ports;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class SavedDiscoveryTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly Opportunity Job = new("Engineer at Acme", "https://jobs.example.org/1", "Closes 2030-05-10.");

    [Fact]
    public async Task No_fetch_until_selection_is_confirmed_and_changed_deadlines_require_a_decision()
    {
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        await store.SaveAsync(new Preferences { SavedJobs = [Job] }, Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        Probe reader = new();
        using HeadlessHost host = folder.Open(fonts, adverts: reader);
        host.Press("Discover", Role.Tab);
        host.Press("Saved jobs", Role.Tab);
        host.Press("Check jobs");
        host.Press(Job.Title, Role.Checkbox);
        Assert.Equal(0, reader.Calls);
        host.Press("Check selected");
        host.WaitFor(() => host.FindAll("View details").Count > 0);
        Assert.Equal(1, reader.Calls);
        host.Press("Review Engineer at Acme");
        host.WaitFor(() => host.FindAll("Hide advert").Count > 0);
        host.Settle();
        host.Press("View details");
        Assert.NotEmpty(host.FindAll("Now · Terraform required."));
        Assert.Equal(Job.Deadline, (await store.LoadAsync(Token)).SavedJobs[0].Deadline);
        host.Press("Use 3 May 2030");
        var updated = (await store.LoadAsync(Token)).SavedJobs[0];
        Assert.Equal(new DateOnly(2030, 5, 3), updated.Deadline);
        Assert.False(updated.Check!.Pending);
        host.Press("Paste advert");
        host.Click("Advert text", Role.TextField);
        host.Type("Engineer at Acme. Closes 2030-05-04.");
        host.Settle();
        host.Press("Compare locally");
        host.Press("Keep current date");
        var pasted = (await store.LoadAsync(Token)).SavedJobs[0];
        Assert.True(pasted.Check!.Latest!.Pasted);
        Assert.Equal(updated.Deadline, pasted.Deadline);
        Assert.Equal(2, reader.Calls);
    }

    [Fact]
    public async Task Manual_links_archive_restore_and_unlink_are_local_and_reversible()
    {
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        var copy = Job with { Title = "Engineer", Url = "https://board.example.org/job" };
        await store.SaveAsync(new Preferences { SavedJobs = [Job, copy] }, Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        Probe reader = new();
        using HeadlessHost host = folder.Open(fonts, adverts: reader);
        host.Press("Discover", Role.Tab);
        host.Press("Saved jobs", Role.Tab);
        host.JobAction(Job.Title, "Manage sources");
        host.Press("Link sources");
        Assert.NotNull((await store.LoadAsync(Token)).SavedJobs[0].Group);
        host.JobAction(Job.Title, "Archive");
        Assert.All((await store.LoadAsync(Token)).SavedJobs, j => Assert.True(j.Archived));
        host.Press("Filter saved jobs", Role.ComboBox);
        host.Press("Archived · 1", Role.Option);
        host.Press("Restore");
        host.Press("Show all saved jobs");
        host.Press("2 sources");
        host.Press("Make preferred");
        Assert.True((await store.LoadAsync(Token)).SavedJobs[1].Preferred);
        host.Press("2 sources");
        host.Press("Unlink jobs.example.org");
        Assert.All((await store.LoadAsync(Token)).SavedJobs, j => Assert.Null(j.Group));
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task Preview_uses_the_selected_provider_and_sending_does_not_change_the_cv_or_date()
    {
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        var first = AdvertCheck.Observe(Job, "Engineer at Acme\nTerraform preferred.", DateTimeOffset.UtcNow);
        var next = AdvertCheck.Observe(first, "Engineer at Acme\nTerraform required.", DateTimeOffset.UtcNow);
        await store.SaveAsync(new Preferences { Connection = new Connection(Provider.ChatGPT, "chosen"), SavedJobs = [next] }, Token);
        var model = new ScriptedModel().On("Prioritise up to",
            """{"changes":[{"before":"Terraform preferred.","now":"Terraform required.","term":"Terraform"}]}""");
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, providers: new OneModel(model), adverts: new Probe());
        host.Press("Discover", Role.Tab);
        host.Press("Saved jobs", Role.Tab);
        host.Press("View details");
        host.Press("What changed for my CV?");
        Assert.Empty(model.Requests);
        host.Press("Send once");
        Assert.Single(model.Requests);
        Assert.NotEmpty(host.FindAll("Check your evidence for this requirement before including it."));
        var saved = await store.LoadAsync(Token);
        Assert.Null(saved.General);
        Assert.Equal(Job.Deadline, saved.SavedJobs[0].Deadline);
    }

    private sealed class Probe : IAdvertReader
    {
        public int Calls { get; private set; }
        public Task<ReadResult> FetchAsync(string address, CancellationToken cancellation) =>
            Task.FromResult<ReadResult>(new SourceText("Engineer at Acme\n" + (++Calls == 1
                ? "Terraform is a plus. Closes 2030-05-10." : "Terraform required. Closes 2030-05-03.")));
    }
}
