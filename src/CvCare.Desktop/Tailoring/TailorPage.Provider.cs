using CvCare.Application.Ai;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Tailoring;

public sealed partial class TailorPage
{
    private static readonly SelectOption[] Providers =
    [
        new("Offline", "Local matching", Symbols.Monitor),
        new("Claude", "Anthropic", Symbols.Sparkle),
        new("OpenAI (API key)", "OpenAI API billing", Symbols.Key),
        new("Gemini", "Google", Symbols.Cloud),
        new("Ollama", "Local server", Symbols.Monitor),
        new("Compatible", "Custom endpoint", Symbols.Sliders),
        new("ChatGPT", "Browser sign-in", Symbols.Chat),
    ];

    private readonly SelectState _provider = new();
    private readonly TextEditor _model = new();
    private readonly Dictionary<Provider, Connection> _choices = [];

    internal void Connected(Connection connection)
    {
        _choices[connection.Provider] = connection;
        _provider.Selected = (int)connection.Provider;
        _model.Value = connection.Model;
        _revision.Choice = null;
    }

    private void ProviderChoice()
    {
        Connection chosen = _revision.Connection;
        using (Column(id: "provider").Gap(8))
        {
            using (Row().Gap(6).ItemsCenter())
            {
                Heading(Symbols.Sparkle, "AI provider");
                Spacer();
                Button("Set up", ConfigureCommand, ButtonKind.Link).Tooltip("Open provider settings");
            }

            Select(_provider, Providers, PickCommand, label: "AI provider").MinHeight(38).FillWidth();
            if (chosen.Provider == Provider.Offline)
            {
                Text("Ranks your own words on this device. Choose an AI provider for rewrites.")
                    .Small().Muted().Wrap();
                return;
            }

            using (Field("Model ID").FillWidth())
            {
                TextField(_model, "Enter a model ID").MinHeight(36).OnChange(ModelChangedCommand);
            }

            if (!chosen.Valid)
            {
                Text(chosen.Provider == Provider.ChatGPT
                    ? "Use Set up to sign in, choose a model and apply settings."
                    : "Enter a valid model ID or check this provider in Settings.").Small().Wrap();
            }
            else if (chosen.Custom)
            {
                Text(chosen.Endpoint).Small().Muted().Wrap();
            }
        }

        Place(_revision.Writing);
    }

    [Command]
    private void Configure() => configure(_revision.Provider);

    [Command]
    private void Pick()
    {
        Provider provider = (Provider)_provider.Selected;
        Connection choice = _choices.GetValueOrDefault(provider) ?? workspace.Preferences.ForProvider(provider);
        _model.Value = choice.Model;
        _revision.Choice = choice;
    }

    [Command]
    private void ModelChanged()
    {
        Connection choice = _revision.Connection with { Model = _model.Value.Trim() };
        _choices[choice.Provider] = choice;
        _revision.Choice = choice;
    }
}
