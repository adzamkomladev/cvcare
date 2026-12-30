using System.Security.Cryptography;
using System.Text;
using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Infrastructure.Anthropic;
using CvCare.Infrastructure.Security;
using CvCare.Infrastructure.SignIn;

namespace CvCare.Infrastructure.Chat;

public sealed class Providers(HttpClient http, bool demo = false) : IProviders
{
    private readonly ChatAccount? _account = demo ? null : new ChatAccount(http);
    private readonly AnthropicOptions _claude = AnthropicOptions.FromEnvironment();
    public IChatAccount? Account => _account;
    public Uri? ClaudeGateway => _claude.BaseUrl == AnthropicOptions.Official ? null : _claude.BaseUrl;

    public IApiKeyStore Keys(Connection connection) => demo ? new SampleKeys() : connection.Provider switch
    {
        Provider.Claude when _claude.BaseUrl == AnthropicOptions.Official => new ApiKeyStore(),
        Provider.Claude => new ApiKeyStore("ANTHROPIC_API_KEY", "CvCare/Claude/" + Scope(_claude.BaseUrl?.ToString() ?? "")),
        Provider.OpenAI => new ApiKeyStore("OPENAI_API_KEY", "CvCare/OpenAI"),
        Provider.Gemini => new ApiKeyStore("GEMINI_API_KEY", "CvCare/Gemini"),
        _ => new ApiKeyStore(null, "CvCare/Endpoint/" + Scope(connection.Endpoint)),
    };

    private static string Scope(string endpoint) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint)));

    public IWebResearch? ResearchFor(Provider provider) => provider switch
    {
        Provider.Claude => new ClaudeResearch(http, this, _claude),
        Provider.ChatGPT when _account is not null => new ResponsesResearch(http, provider, _account.AccessAsync),
        Provider.OpenAI when !demo => new ResponsesResearch(http, provider,
            _ => Task.FromResult(Keys(Connection.Default(provider)).Read())),
        _ => null,
    };

    public ILanguageModel Connect(Connection connection)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(connection.Valid, false);
        if (demo && connection.Provider is not Provider.Claude)
        {
            return new SampleOnly();
        }

        if (connection.Provider == Provider.ChatGPT)
        {
            return new ResponsesModel(http, _account!.AccessAsync, connection.Model);
        }

        if (connection.Provider == Provider.Claude)
        {
            AnthropicOptions options = _claude with { Model = connection.Model };
            return new AnthropicModel(http, Keys(connection), options, TimeProvider.System);
        }

        string root = connection.Provider switch
        {
            Provider.OpenAI => "https://api.openai.com/v1",
            Provider.Gemini => "https://generativelanguage.googleapis.com/v1beta/openai",
            Provider.Ollama or Provider.Compatible => connection.Endpoint.TrimEnd('/'),
            _ => throw new InvalidOperationException("Offline matching has no provider."),
        };
        return new ChatModel(new CompletionsClient(http, new Uri($"{root}/chat/completions"),
            Keys(connection), !connection.Custom), connection.Model);
    }

    private sealed class SampleKeys : IApiKeyStore
    {
        public bool CanSave => false;
        public ApiKeySource Source => ApiKeySource.Environment;
        public string Read() => "stand-in";
        public void Save(string key) { }
        public void Delete() { }
    }

    private sealed class SampleOnly : ILanguageModel
    {
        public Task<ModelReply> AskAsync(ModelRequest request, CancellationToken cancellation) =>
            Task.FromResult<ModelReply>(new AiFailure(AiFailureReason.InvalidRequest,
                "Choose Claude to use the stand-in service in this sample."));
    }
}
