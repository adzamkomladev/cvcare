using CvCare.Application.Ai;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Ports;

public sealed record Preferences
{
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
