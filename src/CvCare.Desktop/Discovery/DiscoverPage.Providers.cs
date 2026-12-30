using CvCare.Application.Ai;
using CvCare.Desktop.Tailoring;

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
        _providerOptions = [.. _available.Select(p => ModelChoice.Providers[(int)p])];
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

    private string Disclosure(Connection connection)
    {
        if (!connection.Valid)
        {
            return "Open Provider settings, sign in to ChatGPT, choose a model and apply settings.";
        }

        string destination = connection.Provider switch
        {
            Provider.ChatGPT => "ChatGPT · plan usage, no API key",
            Provider.OpenAI => "OpenAI · API billing",
            _ => $"{services.Providers.ClaudeGateway?.AbsoluteUri ?? "Anthropic"} · API billing",
        };
        return $"{destination} · {connection.Model}\nOnly your search and career focus are shared for web search.";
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
