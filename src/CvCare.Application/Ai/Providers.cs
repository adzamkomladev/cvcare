using CvCare.Application.Discovery;
using CvCare.Application.Ports;

namespace CvCare.Application.Ai;

public enum Provider { Offline, Claude, OpenAI, Gemini, Ollama, Compatible, ChatGPT }

public sealed record Connection(Provider Provider, string Model, string Endpoint = "")
{
    public static Connection Default(Provider provider) => provider switch
    {
        Provider.Claude => new(provider, "claude-opus-5-6"),
        Provider.OpenAI => new(provider, "gpt-4.1-mini"),
        Provider.ChatGPT => new(provider, ""),
        Provider.Gemini => new(provider, "gemini-2.5-flash"),
        Provider.Ollama => new(provider, "llama3.2", "http://127.0.0.1:11434/v1"),
        Provider.Compatible => new(provider, "", "http://127.0.0.1:1234/v1"),
        _ => new(Provider.Offline, ""),
    };

    public bool Custom => Provider is Provider.Compatible or Provider.Ollama;

    public bool Valid => Enum.IsDefined(Provider) && (Provider == Provider.Offline
        || (Model.Length is > 0 and <= 160 && Model.All(c => char.IsAsciiLetterOrDigit(c) || "-._/:".Contains(c))
            && (!Custom || (Uri.TryCreate(Endpoint, UriKind.Absolute, out Uri? uri) && AllowedEndpoint(uri)))));

    public static bool AllowedEndpoint(Uri? uri) => uri is { IsAbsoluteUri: true, Host.Length: > 0 }
        && uri.UserInfo.Length + uri.Query.Length + uri.Fragment.Length == 0
        && (uri.Scheme == "https" || (uri.Scheme == "http" && uri.IsLoopback));
}

public interface IProviders
{
    IChatAccount? Account { get; }

    /// <summary>An optional gateway that receives Claude requests in place of Anthropic.</summary>
    Uri? ClaudeGateway => null;

    IApiKeyStore Keys(Connection connection);

    ILanguageModel Connect(Connection connection);

    /// <summary>Only adapters with a live search tool and source citations can discover jobs.</summary>
    IWebResearch? ResearchFor(Provider provider) => null;
}
