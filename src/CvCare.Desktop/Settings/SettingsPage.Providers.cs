using CvCare.Application.Ai;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Settings;

public sealed partial class SettingsPage
{
    private static readonly Provider[] Families =
        [Provider.OpenAI, Provider.Claude, Provider.Gemini, Provider.Ollama, Provider.Compatible, Provider.Offline];

    private SelectOption[] _providerOptions = [];
    private readonly SelectState _providers = new();
    private Provider _openAI = Provider.ChatGPT;

    private void RefreshProviders()
    {
        string Detail(Provider provider, string method)
        {
            Connection known = workspace.Preferences.ForProvider(provider);
            return string.IsNullOrEmpty(known.Model) ? method : $"{method} · {known.Model}";
        }

        _providerOptions =
        [
            new("OpenAI", Detail(_openAI, _openAI == Provider.ChatGPT ? "ChatGPT account or API key" : "API key"), Symbols.Chat),
            new("Anthropic", Detail(Provider.Claude, "Claude"), Symbols.Sparkle),
            new("Google", Detail(Provider.Gemini, "Gemini"), Symbols.Cloud),
            new("Ollama", Detail(Provider.Ollama, "Local server"), Symbols.Monitor),
            new("OpenAI-compatible", Detail(Provider.Compatible, "Custom endpoint"), Symbols.Sliders),
            new("Offline matching", "Local ranking · no API key", Symbols.Shield),
        ];
    }

    private void ProviderPicker()
    {
        using (Column().Gap(7))
        {
            Text("Active provider").Small().Bold();
            Select(_providers, _providerOptions, PickCommand, label: "Active provider").FillWidth().MinHeight(42)
                .Disabled(_signing is not null);
        }

        if (_choice == Provider.Offline)
        {
            Text("Ranks your own wording against the job on this device. Choose an AI provider for rewrites.")
                .Small().Muted().Wrap();
            return;
        }

        if (_choice is Provider.OpenAI or Provider.ChatGPT)
        {
            using (Column().Gap(8))
            {
                Text("Connection method").Small().Bold();
                bool stacked = Below(900);
                using (Row(id: "methods").Gap(12).Direction(stacked ? Axis.Column : Axis.Row)
                    .Role(Role.RadioGroup).Label("Connection method").RovingFocus(Roving.Segments))
                {
                    Method(Provider.ChatGPT, Symbols.Chat, "ChatGPT account", "Sign in with your existing plan.", stacked);
                    Method(Provider.OpenAI, Symbols.Key, "API key", "Use your OpenAI API billing.", stacked);
                }
            }
        }

        if (_choice == Provider.ChatGPT)
        {
            ChatGPT();
        }

        bool split = Draft.Custom && !Below(940);
        using (Row().Gap(14).Direction(split ? Axis.Row : Axis.Column))
        {
            Input("Model ID", _model, split);
            if (Draft.Custom)
            {
                Input("API base URL", _endpoint, split).OnChange(EndpointCommand);
            }
        }

        if (!Draft.Valid && _choice != Provider.ChatGPT)
        {
            Text(Draft.Custom ? "Enter a model ID and a valid HTTPS or local loopback API URL."
                : "Enter a model ID without spaces.").Small().Wrap().TextColor(Colors.Warning);
        }

        if (_choice != Provider.ChatGPT)
        {
            Rule();
            Credentials();
        }

        Text("Tailoring shares the advert and relevant profile facts with this provider. Every rewrite is checked locally.")
            .Small().Muted().Wrap().LineHeight(1.4f);
    }

    private void Method(Provider provider, VectorPath icon, string label, string detail, bool stacked)
    {
        bool active = _choice == provider;
        using (Row(id: (int)provider, role: Role.RadioButton, label: label).OnClick(ChooseCommand(provider))
            .Checked(active).Disabled(_signing is not null).Share(!stacked).FillWidth(stacked)
            .Gap(12).Pad(14).ItemsCenter().Radius(10)
            .Fill(active ? Colors.App<Shades>().AccentSoft.WithAlpha(0.55f) : Colors.Surface)
            .Border(active ? 1.5f : 1, active ? Colors.Accent : Colors.Border).HoverFill(Colors.Well))
        {
            Icon(icon, role: Role.Decoration).Size(21).TextColor(active ? Colors.AccentText : Colors.MutedText);
            using (Column().Share().Gap(4))
            {
                Text(label).Bold().Wrap();
                Text(detail).Small().Muted().Wrap();
            }

            using (Row().Size(17).Center().KeepSize().Radius(9)
                .Border(1, active ? Colors.Accent : Colors.FieldBorder).Fill(active ? Colors.Accent : Colors.Surface))
            {
                if (active)
                {
                    Icon(Icons.Check, role: Role.Decoration).Size(12).TextColor(Colors.OnAccent);
                }
            }
        }
    }

    private Element<Command> Input(string label, TextEditor editor, bool split)
    {
        using (Field(label, id: label).Share(split).FillWidth(!split))
        {
            return TextField(editor, editor == _model ? "Choose or enter a model ID" : "https://…/v1").MinHeight(40);
        }
    }

    [Command]
    private void Pick()
    {
        Provider provider = Families[_providers.Selected];
        if (provider == Provider.OpenAI)
        {
            provider = _openAI;
        }

        Choose(provider);
    }
}
