using System.Collections.Concurrent;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Storage;

/// <summary>Only validated documents are counted. A migration reads the current file again before replacing it.</summary>
public sealed class LocalDocuments(DocumentCipher? cipher) : ILocalDocuments
{
    private readonly ConcurrentDictionary<string, Func<CancellationToken, Task>> _legacy = new();
    private readonly ConcurrentDictionary<string, byte> _protected = new();

    public int ProtectedCount => _protected.Count;
    public int LegacyCount => _legacy.Count;

    internal void Record(string path, bool encrypted, Func<CancellationToken, Task> upgrade)
    {
        if (encrypted)
        {
            _protected[path] = 0;
            _legacy.TryRemove(path, out _);
        }
        else
        {
            _legacy[path] = upgrade;
            _protected.TryRemove(path, out _);
        }
    }

    internal void Forget(string path)
    {
        _legacy.TryRemove(path, out _);
        _protected.TryRemove(path, out _);
    }

    public async Task EncryptAsync(CancellationToken cancellation)
    {
        foreach (var upgrade in _legacy.Values)
        {
            cancellation.ThrowIfCancellationRequested();
            await upgrade(cancellation).ConfigureAwait(false);
        }
    }

    public Task BackupAsync(BackupContents contents, string path, string password, CancellationToken cancellation) =>
        Task.Run(() => PortableBackup.Save(contents, path, password, cancellation), cancellation);

    public Task<string> RecoverAsync(string path, string password, CancellationToken cancellation) =>
        Task.Run(() => PortableBackup.RecoverAsync(path, password,
            cipher ?? throw new StorageException("Recovery requires a keyring."), cancellation), cancellation);
}
