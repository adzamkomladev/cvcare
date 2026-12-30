using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class LinkedDiscoveryTests
{
    [Fact]
    public async Task The_encrypted_list_recognises_tracked_urls_after_restart_without_opening_a_cv()
    {
        using TemporaryFolder temp = new();
        var token = TestContext.Current.CancellationToken;
        DataFolder folder = new(temp.Data.Path, new DocumentCipher(new FakeKeys(
            Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)))));
        ApplicationStore store = new(folder);
        var now = DateTimeOffset.UtcNow;
        SearchSpec spec = new("Engineering", "Go", CvSource.Profile, null, Provider.ChatGPT, "chosen", "");
        SearchPlan plan = new(Guid.NewGuid(), "Leeds", spec, 4, 1);
        SearchOrigin origin = new(plan.Id, plan.Name, "Career profile", null, now);
        const string Url = "https://example.org/jobs?id=21";
        JobPosting posting = new("Advert") { Source = new VacancyLink(Url + "&utm_source=mail", origin) };
        JobApplication app = JobApplication.Start(posting, Sample.Brief, Sample.Cv, now);
        await store.SaveAsync(app, token);
        using Workspace workspace = new(new ProfileStore(folder), store, new PreferencesStore(folder), TimeProvider.System);
        await workspace.LoadAsync(token);
        Assert.Equal(app.Id, Assert.Single(workspace.History.ForVacancy(Url)).Id);
        Assert.Null(workspace.History.Find(app.Id));
        Opportunity repeat = new("Developer", Url + "#role", "Go");
        Opportunity other = repeat with { Url = "https://example.org/jobs?id=22" };
        Findings found = new([repeat, other], 1, 1, 1, false);
        var data = DiscoveryState.Record(new(), plan, spec, now, true, found, null, workspace.History.Linked);
        Assert.Equal(other.Url, Assert.Single(data.Discovery.Inbox).Url);
        Assert.Equal(1, data.Discovery.Unread);
        await workspace.OpenAsync(app.Id, token);
        Assert.Equal(origin, workspace.History.Find(app.Id)?.Posting.Source?.Origin);
        await workspace.DeleteAsync(app.Id, token);
        Assert.False(workspace.History.Linked(Url));
    }

    [Fact]
    public void Replacing_or_clearing_a_link_cannot_attribute_a_different_job_to_a_search()
    {
        SearchOrigin search = new(null, "One-off search", "General CV", null, DateTimeOffset.UtcNow);
        VacancyLink original = new("https://example.org/one", search);
        Assert.Same(original, VacancyLink.From(original.Url, original));
        Assert.Null(VacancyLink.From("https://example.org/two", original)!.Origin);
        Assert.Null(VacancyLink.From("", original));
        Assert.Null(VacancyLink.From("file:///cv", original));
    }
}
