using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Ports;

/// <summary>Whether the window is light or dark.</summary>
public enum Appearance
{
    /// <summary>As the rest of the system is.</summary>
    System,
    Light,
    Dark,
}

public sealed record Preferences
{
    public Appearance Appearance { get; init; }
    public bool CheckForUpdates { get; init; } = true;

    public Connection Connection { get; init; } = Connection.Default(Provider.Offline);
    public IReadOnlyList<Connection> OtherProviders { get; init; } = [];
    public IReadOnlyList<Template> Templates { get; init; } = [];
    public PaperStyle DefaultStyle { get; init; } = PaperStyle.Classic;
    public IReadOnlyList<string> DefaultOrder { get; init; } = [];
    public IReadOnlyList<string> DefaultSidebar { get; init; } = Template.StandardSidebar;
    public CvDocument? General { get; init; }
    public IReadOnlyList<JobPreferences> JobProfiles { get; init; } = [];
    public DiscoveryState Discovery { get; init; } = new();
    public IReadOnlyList<Opportunity> SavedJobs { get; init; } = [];
    public IReadOnlyList<string> DismissedJobs { get; init; } = [];

    public Connection ForProvider(Provider provider) => Connection.Provider == provider ? Connection
        : OtherProviders.FirstOrDefault(c => c.Provider == provider) ?? Connection.Default(provider);

    public Preferences Activate(Connection next) => this with
    {
        Connection = next,
        OtherProviders = [.. OtherProviders.Append(Connection)
            .Where(c => c.Provider != next.Provider && c.Provider != Provider.Offline)],
    };
}

public interface IPreferencesStore
{
    Task<Preferences> LoadAsync(CancellationToken cancellation);
    Task SaveAsync(Preferences preferences, CancellationToken cancellation);
}
