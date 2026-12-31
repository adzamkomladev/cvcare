using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class ReadinessDiscoveryTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_draft_review_is_specific_to_the_linked_application_version_and_never_marks_it_applied()
    {
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        Opportunity job = new("Engineer", "https://example.org/1", "Go");
        await store.SaveAsync(new Preferences { SavedJobs = [job] }, Token);
        var advert = new JobPosting(Sample.AdvertText) { Source = new(job.Url) };
        var app = JobApplication.Start(advert, Sample.Brief, Sample.Cv, DateTimeOffset.UtcNow);
        ApplicationStore applications = new(folder.Data);
        await applications.SaveAsync(app, Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts);
        host.Press("Discover", Role.Tab);
        host.Press("Saved jobs", Role.Tab);
        host.JobAction(job.Title, "Prepare application");
        host.Press("I reviewed the latest draft", Role.Checkbox);
        var review = Assert.Single((await store.LoadAsync(Token)).SavedJobs).Conditions!.ReviewedDraft;
        Assert.Equal(new DraftReview(app.Id.Value, app.UpdatedAt), review);
        Assert.NotEqual(new DraftReview(app.Id.Value, app.UpdatedAt.AddSeconds(1)), review);
        Assert.Equal(ApplicationStatus.Draft, Assert.Single((await applications.ListAsync(Token)).Applications).Status);
    }

    [Fact]
    public async Task The_selected_cv_can_lack_a_profile_fact_and_the_applicant_can_review_or_ignore_it()
    {
        using TemporaryFolder folder = new();
        PreferencesStore store = new(folder.Data);
        var job = AdvertCheck.Observe(new("Engineer at Acme", "https://example.org/1", "Python required."),
            "Engineer at Acme\nKubernetes required. Hybrid.", DateTimeOffset.UtcNow);
        var cv = new CvDocument([new Paragraph(Ink.Headline, "Python")], [], PaperStyle.Classic);
        await new ProfileStore(folder.Data).SaveAsync(Sample.Profile, Token);
        await store.SaveAsync(new Preferences { SavedJobs = [job], General = cv }, Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts);
        host.Press("Discover", Role.Tab);
        host.Press("Saved jobs", Role.Tab);
        host.JobAction(job.Title, "Prepare application");
        host.Press("Rank against", Role.ComboBox);
        host.Press("General CV", Role.Option);
        host.Press("Requirements", Role.Tab);
        Assert.NotEmpty(host.FindAll("Open career profile"));
        host.Press("Irrelevant for this job", Role.Checkbox);
        host.Press("I reviewed these requirements", Role.Checkbox);
        host.Press("Preparation", Role.Tab);
        Assert.NotEmpty(host.FindAll("No flagged gaps"));
        host.Press("Overview", Role.Tab);
        host.Press("Correct details");
        host.Press("Confirm detail");
        var saved = await store.LoadAsync(Token);
        var terms = Assert.Single(saved.SavedJobs).Conditions!;
        Assert.Equal("Remote", Assert.Single(terms.Corrections).Value);
        Assert.True(terms.ReviewedRequirements);
        Assert.Equal("Kubernetes required.", Assert.Single(terms.Ignored));
        Assert.Equivalent(cv, saved.General, strict: true);
        host.Press("Reset");
        Assert.Empty((await store.LoadAsync(Token)).SavedJobs[0].Conditions!.Corrections);
    }
}
