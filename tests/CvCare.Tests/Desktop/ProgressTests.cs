using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class ProgressTests
{
    [Fact]
    public async Task The_list_draws_a_page_at_a_time_and_search_still_includes_later_applications()
    {
        using TemporaryFolder folder = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        ApplicationStore store = new(folder.Data);
        for (int i = 0; i <= 40; i++)
        {
            var job = JobApplication.Start(new("Advert"), Sample.Brief with { Title = $"Role {i}" }, Sample.Cv,
                DateTimeOffset.UnixEpoch.AddDays(i));
            await store.SaveAsync(job, TestContext.Current.CancellationToken);
        }

        using HeadlessHost host = folder.Open(fonts);
        host.Press("Applications", Role.Tab);
        Assert.Empty(host.FindAll("Open the CV for Role 0"));
        host.Press("Show more applications");
        Assert.NotEmpty(host.FindAll("Open the CV for Role 0"));
        host.Click("Search role or company", Role.TextField);
        host.Type("Role 0");
        host.Settle();
        Assert.NotEmpty(host.FindAll("Open the CV for Role 0"));
        Assert.Empty(host.FindAll("Open the CV for Role 40"));
    }

    [Fact]
    public async Task A_saved_deadline_is_reachable_even_before_the_first_application()
    {
        using TemporaryFolder folder = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        Opportunity vacancy = new("Engineer", "https://jobs.example.org/one", "Go")
            { ReviewedDate = new(DateOnly.FromDateTime(DateTime.Now).AddDays(1), DateOnly.FromDateTime(DateTime.Now)) };
        await new PreferencesStore(folder.Data).SaveAsync(new Preferences { SavedJobs = [vacancy] },
            TestContext.Current.CancellationToken);
        using HeadlessHost host = folder.Open(fonts);
        host.Press("Applications", Role.Tab);
        host.Press("Review saved Engineer");
        Assert.NotEmpty(host.FindAll("Review Engineer"));
        host.Press("Show all saved jobs");
        Assert.NotEmpty(host.FindAll("Unsave Engineer"));
    }

    [Fact]
    public async Task Confirming_edited_text_and_rescheduling_or_completing_a_reminder_survive_restart()
    {
        using TemporaryFolder folder = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        var token = TestContext.Current.CancellationToken;
        ApplicationStore store = new(folder.Data);
        JobApplication job = JobApplication.Start(new("Advert"), Sample.Brief, Sample.Cv, DateTimeOffset.UtcNow)
            with { Edition = Editions.Create(Sample.Cv, TemplateCatalog.BuiltIn[1]) };
        await store.SaveAsync(job, token);
        using (HeadlessHost host = folder.Open(fonts))
        {
            host.Press("Applications", Role.Tab);
            host.Press("Open the CV for Platform engineer");
            host.Press("Status", Role.ComboBox);
            host.Press("Applied", Role.Option);
            host.Press("CV sent", Role.ComboBox);
            host.Press("Saved edits", Role.Option);
            host.Press("Preview saved edits");
            Assert.Empty(host.FindAll("Edit and export"));
            host.Press("Back");
            host.Press("Confirm sent CV");
            host.Press("View sent copy");
            Assert.NotEmpty(host.FindAll("Read only"));
            Assert.Empty(host.FindAll("Edit and export"));
            host.Press("Back");
            host.Press("Tomorrow");
            host.Press("Save reminder");
            host.Press("Reschedule");
            host.Press("In a week");
            host.Press("Save reminder");
            Assert.Empty(host.Check());
        }

        var read = Assert.Single((await store.ListAsync(token)).Applications);
        Assert.Equal(SentVersion.Edited, read.Sent?.Version);
        Assert.Equivalent(job.Edition, read.Sent?.Copy, strict: true);
        Assert.Equal(DateOnly.FromDateTime(DateTime.Now).AddDays(7), read.Next?.On);
        using HeadlessHost second = folder.Open(fonts);
        second.Press("Applications", Role.Tab);
        second.Press("View progress for Platform engineer");
        second.Press("Done");
        Assert.Null(Assert.Single((await store.ListAsync(token)).Applications).Next);
    }
}
