using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class ApplicationSetupTests : IDisposable
{
    private const string Link = "https://example.org/jobs/42";
    private readonly TemporaryFolder _folder = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Fetching_waits_for_review_and_the_selected_provider_only_receives_the_approved_text()
    {
        await new ProfileStore(_folder.Data).SaveAsync(Sample.Profile with { Roles = [Sample.Acme] }, Token);
        Reader reader = new(new SourceText(Sample.AdvertText));
        Providers providers = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: providers, adverts: reader);
        Click(host, "Tailor a CV", Role.Tab);
        Type(host, "Job vacancy URL", Link);
        Assert.Null(reader.Address);
        Click(host, "Fetch advert");
        Assert.Equal(Link, reader.Address);
        Assert.Null(providers.Used);
        Type(host, "Job title", "Platform Lead");
        Type(host, "Company", "Example");
        Click(host, "AI provider", Role.ComboBox);
        Click(host, "ChatGPT", Role.Option);
        Type(host, "Model ID", "test-model");
        Click(host, "High", Role.RadioButton);
        Click(host, "Browse templates");
        Click(host, "Technical");
        Click(host, "Use for tailoring");
        Assert.Empty(host.Check());
        JobApplication saved = await Save(host);
        Assert.Equal(new Connection(Provider.ChatGPT, "test-model"), providers.Used);
        Assert.All(providers.Model.Requests, request => Assert.Equal(Effort.High, request.Effort));
        Assert.DoesNotContain(providers.Model.Requests, request => request.Input.Contains(Link));
        Assert.Equal(Provider.Offline, (await new PreferencesStore(_folder.Data).LoadAsync(Token)).Connection.Provider);
        Assert.Equal("Platform Lead", saved.Brief.Title);
        Assert.Equal("Example", saved.Brief.Company);
        Assert.Equal(Sample.AdvertText, saved.Posting.Text);
        Assert.Null(saved.Edition);
        Assert.NotNull(saved.Layout);
        Assert.Equal("Technical", saved.Layout.Name);
        Assert.Equal("Skills", Editions.Create(saved.Cv, saved.Layout).Sections[1].Title);
        int calls = providers.Model.Requests.Count;
        Click(host, "Change template");
        Click(host, "Editorial");
        Click(host, "Use for tailoring");
        host.WaitFor(() => host.Semantics().Any(node => node.Name.ToString().StartsWith("Editorial · A4 ·", StringComparison.Ordinal)));
        Assert.Equal(calls, providers.Model.Requests.Count);
        Assert.NotEmpty(host.FindAll("Save application"));
        Click(host, "Save application");
        host.WaitFor(() => host.FindAll("Edit and export").Count > 0);
        var copies = (await new ApplicationStore(_folder.Data).ListAsync(Token)).Applications;
        Assert.Equal(["Editorial", "Technical"], copies.Select(item => item.Layout!.Name).Order());
        Assert.All(copies, item => Assert.Equivalent(saved.Cv, item.Cv, strict: true));
        Click(host, "Applications", Role.Tab);
        Click(host, "New application");
        Assert.NotEmpty(host.FindAll("CVs being tailored"));
        Assert.Empty(host.FindAll("Clear"));
        Assert.NotEmpty(host.FindAll("Classic"));
        Assert.NotEmpty(host.FindAll("Job vacancy URL"));
    }

    [Fact]
    public async Task A_blocked_page_leaves_the_pasted_description_usable()
    {
        await new ProfileStore(_folder.Data).SaveAsync(Sample.Profile, Token);
        Reader reader = new(new ReadFailure("Blocked. Paste the job description."));
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, adverts: reader);
        Click(host, "Tailor a CV", Role.Tab);
        Type(host, "Job advert", Sample.AdvertText);
        Type(host, "Job vacancy URL", Link);
        Click(host, "Fetch advert");
        Assert.NotEmpty(host.FindAll("Blocked. Paste the job description."));
        Assert.Equal(Sample.AdvertText, (await Save(host)).Posting.Text);
    }

    [Fact]
    public async Task Existing_text_is_only_replaced_with_confirmation()
    {
        await new ProfileStore(_folder.Data).SaveAsync(Sample.Profile, Token);
        Reader reader = new(new SourceText(Sample.AdvertText));
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, adverts: reader);
        Click(host, "Tailor a CV", Role.Tab);
        Type(host, "Job advert", "Pasted manually");
        Type(host, "Job vacancy URL", Link);
        Click(host, "Fetch advert");
        Assert.NotEmpty(host.FindAll("Replace this job description?"));
        Click(host, "Cancel");
        Click(host, "Fetch advert");
        Click(host, "Replace advert");
        Click(host, "Clear");
        Assert.NotEmpty(host.FindAll("Clear this form?"));
        Click(host, "Cancel");
        Assert.Equal(Sample.AdvertText, (await Save(host)).Posting.Text);
    }

    [Fact]
    public async Task The_library_keeps_named_styles_and_the_default_separate_from_a_single_application()
    {
        await new ProfileStore(_folder.Data).SaveAsync(Sample.Profile, Token);
        PreferencesStore store = new(_folder.Data);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts);
        Click(host, "Templates", Role.Tab);
        Click(host, "Open designer");
        Click(host, "Modern");
        Click(host, "Content", Role.Tab);
        Click(host, "Education");
        Click(host, "Move to main column");
        Click(host, "Design", Role.Tab);
        Type(host, "Template name", "My layout");
        Click(host, "Save template");
        host.WaitFor(() => host.FindAll("Templates updated").Count > 0);
        Click(host, "Templates", Role.Tab);
        Click(host, "Graduate");
        Click(host, "Set as default");
        host.WaitFor(() => host.FindAll("Default template saved").Count > 0);
        Click(host, "My layout");
        Click(host, "Use for tailoring");
        Type(host, "Job advert", Sample.AdvertText);
        JobApplication saved = await Save(host);
        Assert.Equal(PaperStyle.Modern, saved.Layout?.Style);
        Assert.Equal(["Skills"], saved.Layout!.Sidebar);
        Preferences preferences = await store.LoadAsync(Token);
        Assert.Equal("Graduate", TemplateCatalog.Default(preferences).Name);
        Assert.Equal("My layout", Assert.Single(preferences.Templates).Name);
        Click(host, "Templates", Role.Tab);
        Click(host, "Remove My layout");
        Click(host, "Remove");
        host.WaitFor(() => host.FindAll("Template removed").Count > 0);
        Assert.Empty((await store.LoadAsync(Token)).Templates);
        Assert.Equal(PaperStyle.Modern, Assert.Single((await new ApplicationStore(_folder.Data)
            .ListAsync(Token)).Applications).Layout?.Style);
    }

    private async Task<JobApplication> Save(HeadlessHost host)
    {
        Click(host, "Tailor my CV");
        host.WaitFor(() => host.FindAll("Save application").Count > 0);
        Click(host, "Save application");
        host.WaitFor(() => host.FindAll("Edit and export").Count > 0);
        return Assert.Single((await new ApplicationStore(_folder.Data).ListAsync(Token)).Applications);
    }

    private static void Type(HeadlessHost host, string field, string value)
    {
        host.Click(field, Role.TextField);
        host.Type(value);
        host.Settle();
    }

    private static void Click(HeadlessHost host, string name, Role role = Role.Button)
    {
        host.Click(name, role);
        host.Settle();
    }

    private sealed class Reader(ReadResult result) : IAdvertReader
    {
        public string? Address { get; private set; }

        public Task<ReadResult> FetchAsync(string address, CancellationToken cancellation)
        {
            Address = address;
            return Task.FromResult(result);
        }
    }

    private sealed class Providers : IProviders
    {
        public ScriptedModel Model { get; } = ScriptedModel.Working();
        public Connection? Used { get; private set; }
        public IChatAccount? Account => null;
        public IApiKeyStore Keys(Connection connection) => new FakeKeys("fixture");

        public ILanguageModel Connect(Connection connection)
        {
            Used = connection;
            return Model;
        }
    }
}
