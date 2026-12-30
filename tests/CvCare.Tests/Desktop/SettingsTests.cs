using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Export;
using CvCare.Desktop.Look;
using CvCare.Domain.Jobs;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class SettingsTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly SettingsProviders _providers = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task A_legacy_workspace_warns_until_encryption_finishes()
    {
        await new ProfileStore(_folder.Data).SaveAsync(Sample.Profile, Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        DocumentCipher cipher = new(new FakeKeys(Convert.ToBase64String(new byte[32])));
        using HeadlessHost host = _folder.Open(fonts, providers: _providers, cipher: cipher);
        host.WaitFor(() => host.FindAll("Unencrypted files · CV Care v" + BuildInfo.Version).Count > 0);
        Click(host, "Settings", Role.Tab);
        Click(host, "Encrypt existing files");
        host.WaitFor(() => host.FindAll("Encrypted · CV Care v" + BuildInfo.Version).Count > 0);
        Assert.True(DocumentCipher.Encrypted(await File.ReadAllBytesAsync(_folder.Data.ProfileFile, Token)));
        Assert.Empty(host.FindAll("Encrypt existing files"));
    }

    [Fact]
    public void The_sidebar_and_settings_identify_the_running_build_and_sample_data()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts);
        Assert.False(string.IsNullOrWhiteSpace(BuildInfo.Version));
        Click(host, "Sample data · CV Care v" + BuildInfo.Version);
        Assert.NotEmpty(host.FindAll(Brand.Version));
        Assert.NotEmpty(host.FindAll(Brand.Build));
        Assert.NotEmpty(host.FindAll("Copy version"));
        Assert.Empty(host.Check());
    }

    [Fact]
    public async Task Switching_defaults_keeps_the_chosen_models_and_template_across_restarts()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using (HeadlessHost host = _folder.Open(fonts, providers: _providers))
        {
            Click(host, "Provider settings");
            ProviderMenu(host, "OpenAI");
            Click(host, "API key", Role.RadioButton);
            Replace(host, "Model ID", "my-openai-model");
            Click(host, "Default template", Role.ComboBox);
            Click(host, "Graduate", Role.Option);
            Click(host, "Apply settings");
            ProviderMenu(host, "Anthropic");
            Replace(host, "Model ID", "my-claude-model");
            Click(host, "Apply settings");
        }

        PreferencesStore store = new(_folder.Data);
        var first = await store.LoadAsync(Token);
        Assert.Equal("Graduate", TemplateCatalog.Default(first).Name);
        Assert.Equal("my-claude-model", first.Connection.Model);
        Assert.Equal("my-openai-model", first.ForProvider(Provider.OpenAI).Model);
        using HeadlessHost second = _folder.Open(fonts, providers: _providers);
        Click(second, "Settings", Role.Tab);
        ProviderMenu(second, "OpenAI");
        Click(second, "Apply settings");
        var updated = await store.LoadAsync(Token);
        Assert.Equal(new Connection(Provider.OpenAI, "my-openai-model"), updated.Connection);
        Assert.Equal("my-claude-model", updated.ForProvider(Provider.Claude).Model);
        Assert.Empty(second.Check());
    }

    [Fact]
    public async Task Account_sign_in_and_key_storage_are_separate_and_removal_requires_confirmation()
    {
        SearchSpec spec = new("Cloud", "Go", CvSource.Profile, null, Provider.ChatGPT, "second-model", "");
        SearchPlan plan = new(Guid.NewGuid(), "Jobs", spec, 4, 2) { LastRun = DateTimeOffset.UtcNow };
        PreferencesStore store = new(_folder.Data);
        await store.SaveAsync(new() { Discovery = new DiscoveryState().Put(plan) }, Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: _providers);
        Click(host, "Settings", Role.Tab);
        ProviderMenu(host, "OpenAI");
        Click(host, "Continue with ChatGPT");
        Assert.NotEmpty(host.FindAll("Session saved"));
        Click(host, "second-model");
        Click(host, "Apply settings");
        var saved = await new PreferencesStore(_folder.Data).LoadAsync(Token);
        Assert.Equal(new Connection(Provider.ChatGPT, "second-model"), saved.Connection);
        Click(host, "API key", Role.RadioButton);
        Click(host, "API key", Role.PasswordText);
        host.Type("stand-in");
        host.Settle();
        Click(host, "Store key");
        Assert.Equal(Provider.OpenAI, _providers.SavedFor);
        Assert.NotEmpty(host.FindAll("Key saved"));
        Click(host, "Remove");
        Click(host, "Cancel");
        Assert.NotNull(_providers.SavedFor);
        Click(host, "Remove");
        Click(host, "Remove key");
        Assert.Null(_providers.SavedFor);
        Click(host, "ChatGPT account", Role.RadioButton);
        Click(host, "Sign out");
        Assert.False(_providers.HasSavedSession);
        Assert.True(Assert.Single((await store.LoadAsync(Token)).Discovery.Plans).Paused);
        Assert.Empty(host.Check());
    }

    [Fact]
    public void Endpoint_edits_wait_for_a_pause_and_query_credentials_off_the_editor_thread()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: _providers);
        Click(host, "Settings", Role.Tab);
        ProviderMenu(host, "Ollama");
        host.WaitFor(() => !_providers.Lookups.IsEmpty);
        _providers.Lookups.Clear();
        Click(host, "API base URL", Role.TextField);
        host.Key(Keys.A, KeyModifiers.Ctrl);
        host.Type("https://example.test");
        host.Type("/v1");
        host.WaitFor(() => !_providers.Lookups.IsEmpty);
        Assert.NotEqual(Environment.CurrentManagedThreadId, Assert.Single(_providers.Lookups));
    }

    [Fact]
    public void Changing_endpoint_or_provider_drops_an_unsubmitted_key()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: _providers);
        Click(host, "Settings", Role.Tab);
        ProviderMenu(host, "Ollama");
        Click(host, "API key", Role.PasswordText);
        host.Type("stand-in");
        host.Settle();
        Replace(host, "API base URL", "https://example.org/v1");
        Click(host, "Apply settings");
        Assert.Null(_providers.SavedFor);
        Click(host, "API key", Role.PasswordText);
        host.Type("stand-in");
        host.Settle();
        ProviderMenu(host, "Google");
        Click(host, "Apply settings");
        Assert.Null(_providers.SavedFor);
    }

    [Fact]
    public async Task The_overview_opens_existing_facts_and_returns_after_saving()
    {
        ProfileStore profiles = new(_folder.Data);
        await profiles.SaveAsync(Sample.Profile, Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts);
        Assert.NotEmpty(host.FindAll(Sample.Migration.Text));
        Assert.Empty(host.FindAll("Full name", Role.TextField));
        Click(host, "Edit details");
        Replace(host, "Headline", "Platform engineer");
        Click(host, "Save");
        Assert.NotEmpty(host.FindAll("Edit details"));
        Assert.Equal("Platform engineer", (await profiles.LoadAsync(Token)).Headline);
        Click(host, "Edit Skills");
        Assert.NotEmpty(host.FindAll("Your skills", Role.TextField));
        Assert.Empty(host.Check());
    }

    private static void ProviderMenu(HeadlessHost host, string provider)
    {
        Click(host, "Active provider", Role.ComboBox);
        Click(host, provider, Role.Option);
    }

    private static void Replace(HeadlessHost host, string field, string value)
    {
        Click(host, field, Role.TextField);
        host.Key(Keys.A, KeyModifiers.Ctrl);
        host.Type(value);
        host.Settle();
    }

    private static void Click(HeadlessHost host, string name, Role role = Role.Button)
    {
        host.Click(name, role);
        host.Settle();
    }
}
