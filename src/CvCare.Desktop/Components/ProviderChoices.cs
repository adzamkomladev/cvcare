using CvCare.Desktop.Look;

namespace CvCare.Desktop.Components;

internal static class ProviderChoices
{
    internal static readonly SelectOption[] Options =
    [
        new("Offline", "Local matching", Symbols.Monitor),
        new("Claude", "Anthropic", Symbols.Sparkle),
        new("OpenAI (API key)", "OpenAI API billing", Symbols.Key),
        new("Gemini", "Google", Symbols.Cloud),
        new("Ollama", "Local server", Symbols.Monitor),
        new("Compatible", "Custom endpoint", Symbols.Sliders),
        new("ChatGPT", "Browser sign-in", Symbols.Chat),
    ];
}
