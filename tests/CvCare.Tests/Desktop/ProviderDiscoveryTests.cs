using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class ProviderDiscoveryTests
{
    [Fact]
    public async Task Uses_the_configured_account_and_searches_the_selected_edition_without_sending_contact_fields()
    {
        using TemporaryFolder folder = new();
        CancellationToken token = TestContext.Current.CancellationToken;
        Connection account = new(Provider.ChatGPT, "selected-model");
        CvDocument general = Document("Designer");
        await new PreferencesStore(folder.Data).SaveAsync(new Preferences { Connection = account, General = general }, token);
        JobApplication job = JobApplication.Start(new("Advert"), Sample.Brief, Sample.Cv, DateTimeOffset.UtcNow)
            with { Edition = Document("Editor") };
        await new ApplicationStore(folder.Data).SaveAsync(job, token);
        Probe probe = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, providers: new SettingsProviders { Research = probe });
        host.Press("Discover", Role.Tab);
        host.Click("Job search", Role.TextField);
        host.Type("Leeds");
        host.Press("Starting CV", Role.ComboBox);
        host.Press("General CV", Role.Option);
        host.Press("Find jobs");
        Assert.Equal(account, probe.Used);
        Assert.Contains("Designer", probe.Input);
        Assert.DoesNotContain("Hidden", probe.Input);
        Assert.DoesNotContain("example.com", probe.Input);
        host.Press("Edit search");
        host.Press("Starting CV", Role.ComboBox);
        host.Press("Platform engineer", Role.Option);
        host.Press("Find jobs");
        Assert.Contains("Kubernetes", probe.Input);
        host.Press("Edit search");
        host.Press("Use saved edits", Role.Checkbox);
        host.Press("AI provider", Role.ComboBox);
        host.Press("OpenAI (API key)", Role.Option);
        host.Press("Find jobs");
        Assert.Equal(Provider.OpenAI, probe.Used?.Provider);
        Assert.Contains("Editor", probe.Input);
        Assert.DoesNotContain("Kubernetes", probe.Input);
        Assert.Equal(account, (await new PreferencesStore(folder.Data).LoadAsync(token)).Connection);
    }

    private static CvDocument Document(string headline) => new(
        [new Paragraph(Ink.Headline, headline), new Paragraph(Ink.Contact, "ada@example.com")],
        [new PaperSection("Skills", false, [new PaperItem([new Paragraph(Ink.Skill, "Hidden", false)])])],
        PaperStyle.Classic);

    private sealed class Probe : IWebResearch
    {
        public Connection? Used { get; private set; }
        public string? Input { get; private set; }
        public Task<DiscoveryResult> SearchAsync(Connection connection, string request, CancellationToken cancellation)
        {
            Used = connection;
            Input = request;
            return Task.FromResult<DiscoveryResult>(new Findings([], 1, 50, 20, false));
        }
    }
}
