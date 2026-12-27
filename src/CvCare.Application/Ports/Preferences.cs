using CvCare.Application.Ai;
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

    public Connection Connection { get; init; } = Connection.Default(Provider.Offline);
    public IReadOnlyList<Template> Templates { get; init; } = [];
    public PaperStyle DefaultStyle { get; init; } = PaperStyle.Classic;
    public IReadOnlyList<string> DefaultOrder { get; init; } = [];
    public CvDocument? General { get; init; }
}

public interface IPreferencesStore
{
    Task<Preferences> LoadAsync(CancellationToken cancellation);
    Task SaveAsync(Preferences preferences, CancellationToken cancellation);
}
