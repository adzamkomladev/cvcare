using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Tailoring;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Tailoring;

/// <summary>Who words a CV and how: the provider, its model, the effort and the length. Each CV keeps its own.</summary>
internal sealed partial class ModelChoice(Workspace workspace, Action<Provider> configure, Uri? claudeGateway) : View
{
    internal static readonly SelectOption[] Providers =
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

    public Connection Connection { get; private set; } = workspace.Preferences.Connection;
    public TailoringOptions Options { get; private set; } = new();
    public bool Offline => Connection.Provider is Provider.Offline;

    /// <summary>Where the profile goes, for the user to know before it does.</summary>
    public string Recipient => Connection switch
    {
        { Provider: Provider.Claude } when claudeGateway is not null && Connection.AllowedEndpoint(claudeGateway)
            => $"Claude via {claudeGateway.GetLeftPart(UriPartial.Authority)}",
        { Custom: true, Valid: true } => Connection.Endpoint,
        _ => Connection.Provider.ToString(),
    };

    public string Destination => Offline ? "Stays on this device." : $"Your selected facts and the advert go to {Recipient}.";

    public void Use(Connection connection)
    {
        Connection = connection;
        _choices[connection.Provider] = connection;
        _provider.Selected = (int)connection.Provider;
        _model.Value = connection.Model;
    }

    /// <summary>The same choice for another CV, which can then change by itself.</summary>
    public ModelChoice Copy()
    {
        ModelChoice copy = new(workspace, configure, claudeGateway) { Options = Options, _excludeSummary = _excludeSummary };
        copy._excluded.UnionWith(_excluded);
        copy.Use(Connection);
        return copy;
    }

    protected override void Render()
    {
        using (Column(id: "provider").Gap(8).FillWidth())
        {
            using (Row().Gap(6).ItemsCenter())
            {
                Text("AI provider").Bold().Grow();
                Button("Set up", ConfigureCommand, ButtonKind.Link).Tooltip("Open provider settings");
            }

            Select(_provider, Providers, PickCommand, label: "AI provider").MinHeight(38).FillWidth();
            if (Offline)
            {
                Text("Ranks your own words. Choose an AI provider to have them reworded for the job.").Small().Muted().Wrap();
                return;
            }

            TextField(_model, "Enter a model ID", label: "Model ID").MinHeight(38).FillWidth().OnChange(ModelChangedCommand);
            if (!Connection.Valid)
            {
                Text(Connection.Provider == Provider.ChatGPT
                    ? "Use Set up to sign in, choose a model and apply settings."
                    : "Enter a valid model ID or check this provider in Settings.").Small().Wrap();
            }
            else if (Connection.Custom)
            {
                Text(Connection.Endpoint).Small().Muted().Wrap();
            }
        }

        Sharing();
        Writing();
    }

    private void Writing()
    {
        using (Column(id: "effort").Gap(4))
        {
            Text("AI effort").Bold();
            using (CurrentUi.Options("AI effort"))
            {
                Segment("Auto", Options.Effort is null, ThinkCommand(null), id: -1);
                foreach (Effort effort in Enum.GetValues<Effort>())
                {
                    Segment(effort.ToString(), Options.Effort == effort, ThinkCommand(effort), id: (int)effort);
                }
            }
        }

        using (Column(id: "detail").Gap(4))
        {
            Text("Level of detail").Bold();
            using (CurrentUi.Options("Level of detail"))
            {
                foreach (Detail detail in Enum.GetValues<Detail>())
                {
                    Segment(detail.ToString(), Options.Detail == detail, SayCommand(detail), id: (int)detail)
                        .Tooltip(detail switch
                        {
                            Detail.Concise => "One summary sentence, one or two points a role",
                            Detail.Detailed => "Up to three summary sentences, six points a role",
                            _ => "A short summary, up to four points a role",
                        });
                }
            }
        }
    }

    [Command]
    private void Configure() => configure(Connection.Provider);

    [Command]
    private void Pick()
    {
        Provider provider = (Provider)_provider.Selected;
        Use(_choices.GetValueOrDefault(provider) ?? workspace.Preferences.ForProvider(provider));
    }

    [Command]
    private void ModelChanged() =>
        _choices[Connection.Provider] = Connection = Connection with { Model = _model.Value.Trim() };

    [Command]
    private void Think(Effort? effort) => Options = Options with { Effort = effort };

    [Command]
    private void Say(Detail detail) => Options = Options with { Detail = detail };
}
