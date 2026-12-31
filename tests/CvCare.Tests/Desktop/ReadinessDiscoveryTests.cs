using CvCare.Application.Ports;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class ReadinessDiscoveryTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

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
