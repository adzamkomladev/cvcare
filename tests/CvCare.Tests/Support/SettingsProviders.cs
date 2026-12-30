using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;

namespace CvCare.Tests.Support;

/// <summary>Only record the destination, never the value typed into the password field.</summary>
internal sealed class SettingsProviders : IProviders, IChatAccount
{
    public System.Collections.Concurrent.ConcurrentQueue<int> Lookups { get; } = [];
    public Provider? SavedFor { get; private set; }
    public bool HasSavedSession { get; private set; }
    public IChatAccount Account => this;
    public IWebResearch? Research { get; init; }
    public bool SampleOnly { get; init; }
    public IWebResearch? ResearchFor(Provider provider) =>
        provider == Provider.Claude || (!SampleOnly && provider is Provider.ChatGPT or Provider.OpenAI) ? Research : null;

    public Task<AccountState> SignInAsync(bool signOut, CancellationToken cancellation)
    {
        HasSavedSession = !signOut;
        return Task.FromResult(signOut ? new AccountState("Signed out", [])
            : new AccountState("Connected", ["first-model", "second-model"]));
    }

    public IApiKeyStore Keys(Connection connection) => new Credentials(this, connection.Provider);
    public ILanguageModel Connect(Connection connection) => throw new NotSupportedException();

    private sealed class Credentials(SettingsProviders owner, Provider provider) : IApiKeyStore
    {
        public bool CanSave => true;
        public ApiKeySource Source
        {
            get
            {
                owner.Lookups.Enqueue(Environment.CurrentManagedThreadId);
                return owner.SavedFor == provider ? ApiKeySource.Saved : ApiKeySource.None;
            }
        }
        public string? Read() => throw new NotSupportedException();
        public void Save(string key) => owner.SavedFor = provider;
        public void Delete() => owner.SavedFor = null;
    }
}
