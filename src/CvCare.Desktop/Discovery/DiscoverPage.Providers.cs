using CvCare.Application.Ai;
using CvCare.Desktop.Components;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private readonly SelectState _provider = new();
    private Provider[] _available = [];
    private SelectOption[] _providerOptions = [];
    private Connection? _default;
    private Provider? _chosen;

    private Connection SelectedConnection => workspace.Preferences.ForProvider(_available[_provider.Selected]);

    private void RefreshProviders()
    {
        Connection current = workspace.Preferences.Connection;
        if (_default == current)
        {
            return;
        }

        _default = current;
        _available = [.. Enum.GetValues<Provider>().Where(p => services.Providers.ResearchFor(p) is not null)];
        _providerOptions = [.. _available.Select(p => ProviderChoices.Options[(int)p])];
        if (_available.Length == 0)
        {
            return;
        }

        Provider first = _chosen ?? new[] { current }.Concat(workspace.Preferences.OtherProviders.Reverse())
            .Select(c => c.Provider).FirstOrDefault(_available.Contains,
                _available.Contains(Provider.ChatGPT) ? Provider.ChatGPT : _available[0]);
        _provider.Selected = Math.Max(0, Array.IndexOf(_available, first));
    }

    private void ProviderPicker()
    {
        if (_available.Length > 0)
        {
            using (Column().Gap(6).Share(!Below(940)).FillWidth(Below(940)))
            {
                Text("AI provider").Small().Bold();
                Select(_provider, _providerOptions, ChooseProviderCommand, label: "AI provider")
                    .FillWidth().MinHeight(40).Disabled(Busy);
            }
        }
    }

    private void Disclosure(Connection connection)
    {
        if (!connection.Valid)
        {
            Text(connection.Provider == Provider.ChatGPT
                ? "Open Provider settings, sign in to ChatGPT, choose a model and apply settings."
                : "Choose a model in Provider settings and apply settings.").Small().Muted().Wrap();
            return;
        }

        string destination = connection.Provider switch
        {
            Provider.ChatGPT => "ChatGPT · plan usage, no API key",
            Provider.OpenAI => "OpenAI · API billing",
            _ => $"{services.Providers.ClaudeGateway?.AbsoluteUri ?? "Anthropic"} · API billing",
        };
        using (Column().Gap(3))
        {
            Text($"{destination} · {connection.Model}").Small().Bold().Wrap();
            if (connection.Provider is Provider.OpenAI or Provider.Claude)
            {
                Text(connection.Provider == Provider.Claude && services.Providers.ClaudeGateway is not null
                    ? "Up to 3 web searches plus tokens. Your gateway sets the rates."
                    : "Up to 3 web searches (about $0.03 at standard rates) plus token charges.").Small().Muted().Wrap();
            }

            Text(_kind == SearchKind.Employer ? "Your employer choice, search and career focus are shared."
                : _kind == SearchKind.Similar ? "Your search, career focus and reference keywords are shared."
                : "Only your search and career focus are shared for web search.").Small().Muted().Wrap();
        }
    }

    [Command]
    private void ChooseProvider()
    {
        _problem = null;
        _chosen = SelectedConnection.Provider;
    }

    [Command]
    private void Settings() => configure(SelectedConnection.Provider);
}
