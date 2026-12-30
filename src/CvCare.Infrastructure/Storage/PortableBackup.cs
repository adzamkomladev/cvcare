using System.Security.Cryptography;
using System.Text.Json;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Storage;

/// <summary>Version 1 contains a complete snapshot, independent of the machine's credential store.</summary>
internal static class PortableBackup
{
    private static ReadOnlySpan<byte> Magic => "CvBackup1"u8;
    private const int Salt = 16;
    private const int Nonce = 12;
    private const int Tag = 16;
    private const int Limit = 128 * 1024 * 1024;
    private static int Header => Magic.Length + Salt + Nonce + Tag;

    public static void Save(BackupContents contents, string path, string password, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (password.Trim().Length < 16 || !path.EndsWith(".cvcare", StringComparison.OrdinalIgnoreCase))
        {
            throw new StorageException("Use a passphrase of at least 16 characters and a .cvcare filename.");
        }

        string draft = $"{path}.{Guid.NewGuid():N}.tmp";
        byte[] plain = JsonSerializer.SerializeToUtf8Bytes(new Document<BackupContents>(1, contents),
            StorageJson.Default.DocumentBackupContents);
        try
        {
            if (plain.Length > Limit - Header)
            {
                throw new StorageException("This backup would exceed 128 MiB.");
            }

            byte[] envelope = new byte[Header + plain.Length];
            Magic.CopyTo(envelope);
            RandomNumberGenerator.Fill(envelope.AsSpan(Magic.Length, Salt + Nonce));
            Crypt(password, envelope, plain, save: true);
            cancellation.ThrowIfCancellationRequested();
            using (FileStream stream = new(draft, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(envelope);
                stream.Flush(true);
            }

            File.Move(draft, path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or CryptographicException)
        {
            throw new StorageException("Couldn't create a backup. Choose a new name in a writable folder.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
            try { File.Delete(draft); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }

    public static async Task<string> RecoverAsync(
        string path, string password, DocumentCipher cipher, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        try
        {
            BackupContents data = Read(path, password);
            cancellation.ThrowIfCancellationRequested();
            string target = $"{path}.restored-{Guid.NewGuid():N}";
            DataFolder folder = new(target, cipher);
            await new ProfileStore(folder).SaveAsync(data.Profile, cancellation);
            // Restoring onto another machine must never opt that account into network requests.
            var restored = data.Preferences with { Discovery = data.Preferences.Discovery.PauseAll() };
            await new PreferencesStore(folder).SaveAsync(restored, cancellation);
            ApplicationStore store = new(folder);
            foreach (var application in data.Applications)
            {
                await store.SaveAsync(application, cancellation);
            }

            return target;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or CryptographicException or JsonException)
        {
            throw Invalid();
        }
    }

    private static BackupContents Read(string path, string password)
    {
        using FileStream stream = File.OpenRead(path);
        if (stream.Length <= Header || stream.Length > Limit)
        {
            throw Invalid();
        }

        byte[] envelope = new byte[stream.Length];
        stream.ReadExactly(envelope);
        if (!envelope.AsSpan().StartsWith(Magic))
        {
            throw Invalid();
        }

        byte[] plain = new byte[envelope.Length - Header];
        try
        {
            Crypt(password, envelope, plain, save: false);
            if (JsonSerializer.Deserialize(plain, StorageJson.Default.DocumentBackupContents)
                is not { Version: 1, Data: { } data } || !DocumentChecks.Valid(data.Profile)
                || !DocumentChecks.Valid(data.Preferences) || data.Applications.Any(job => !DocumentChecks.Valid(job)
                    || job.Id.Value.Length is 0 or > 64 || !job.Id.Value.All(char.IsAsciiLetterOrDigit))
                || data.Applications.DistinctBy(job => job.Id.Value, StringComparer.OrdinalIgnoreCase).Count() != data.Applications.Count)
            {
                throw Invalid();
            }

            return data;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    private static void Crypt(string password, Span<byte> envelope, Span<byte> plain, bool save)
    {
        Span<byte> key = stackalloc byte[32];
        try
        {
            Rfc2898DeriveBytes.Pbkdf2(password, envelope.Slice(Magic.Length, Salt), key, 600_000, HashAlgorithmName.SHA256);
            using AesGcm aes = new(key, Tag);
            var nonce = envelope.Slice(Magic.Length + Salt, Nonce);
            var tag = envelope.Slice(Header - Tag, Tag);
            if (save)
            {
                aes.Encrypt(nonce, plain, envelope[Header..], tag, Magic);
            }
            else
            {
                aes.Decrypt(nonce, envelope[Header..], tag, plain, Magic);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static StorageException Invalid() => new("Couldn't open the backup. Check the file and passphrase.");
}
