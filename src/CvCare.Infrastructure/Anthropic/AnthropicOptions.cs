namespace CvCare.Infrastructure.Anthropic;

/// <summary>How to reach Claude.</summary>
public sealed record AnthropicOptions
{
    /// <summary>Points CvCare at a gateway, or at a stand-in for a scripted run. The official SDKs read it too.</summary>
    public const string BaseUrlVariable = "ANTHROPIC_BASE_URL";

    public Uri BaseUrl { get; init; } = new("https://api.anthropic.com");

    public string Model { get; init; } = "claude-opus-5-6";

    /// <summary>The most a reply may use, thinking included. A ceiling, not a target: only what is used is
    /// billed.</summary>
    public int MaxTokens { get; init; } = 64_000;

    /// <summary>How long a reply may go silent before it counts as lost.</summary>
    public TimeSpan Silence { get; init; } = TimeSpan.FromMinutes(3);

    /// <summary>The waits before trying again when the service is busy and doesn't say how long to wait.</summary>
    public IReadOnlyList<TimeSpan> RetryDelays { get; init; } = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(4)];

    /// <summary>The longest wait the service may ask for before the user is told instead.</summary>
    public TimeSpan LongestRetryDelay { get; init; } = TimeSpan.FromSeconds(30);

    public static AnthropicOptions FromEnvironment() =>
        Uri.TryCreate(Environment.GetEnvironmentVariable(BaseUrlVariable), UriKind.Absolute, out Uri? address)
            ? new AnthropicOptions { BaseUrl = address }
            : new AnthropicOptions();
}
