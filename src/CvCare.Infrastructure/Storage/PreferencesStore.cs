using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Storage;

public sealed class PreferencesStore(DataFolder folder) : IPreferencesStore
{
    private readonly DocumentFile<Preferences> _file =
        new(Path.Combine(folder.Path, "preferences.json"), StorageJson.Default.DocumentPreferences, folder.Cipher);

    public async Task<Preferences> LoadAsync(CancellationToken cancellation) =>
        await _file.ReadAsync(cancellation) ?? new();

    public Task SaveAsync(Preferences preferences, CancellationToken cancellation) =>
        _file.WriteAsync(preferences, cancellation);
}
