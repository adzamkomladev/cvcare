using System.Security.Cryptography;
using System.Text;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Storage;

/// <summary>Only the marker, nonce and authentication tag precede the ciphertext. Bind it to its filename.</summary>
public sealed class DocumentCipher(IApiKeyStore keys)
{
    private static ReadOnlySpan<byte> Magic => "CvCare-1"u8;
    private const int Header = 8 + 12 + 16;
    private readonly Lock _gate = new();
    private byte[]? _key;

    public static bool Encrypted(ReadOnlySpan<byte> data) => data.StartsWith(Magic);

    public byte[] Protect(byte[] data, string name)
    {
        byte[] output = new byte[Header + data.Length];
        Magic.CopyTo(output);
        Span<byte> nonce = output.AsSpan(8, 12);
        RandomNumberGenerator.Fill(nonce);
        using AesGcm aes = new(Key(create: true), 16);
        aes.Encrypt(nonce, data, output.AsSpan(Header), output.AsSpan(20, 16), Encoding.UTF8.GetBytes(name));
        return output;
    }

    public byte[] Open(byte[] data, string name)
    {
        if (data.Length < Header || !Encrypted(data))
        {
            throw Invalid();
        }

        byte[] plain = new byte[data.Length - Header];
        try
        {
            using AesGcm aes = new(Key(create: false), 16);
            aes.Decrypt(data.AsSpan(8, 12), data.AsSpan(Header), data.AsSpan(20, 16), plain,
                Encoding.UTF8.GetBytes(name));
            return plain;
        }
        catch (CryptographicException)
        {
            throw Invalid();
        }
    }

    private byte[] Key(bool create)
    {
        lock (_gate)
        {
            if (_key is not null)
            {
                return _key;
            }

            using Mutex mutex = new(false, "CvCare-Storage-Initialization");
            try
            {
                if (!mutex.WaitOne(TimeSpan.FromSeconds(20)))
                {
                    throw Invalid();
                }
            }
            catch (AbandonedMutexException)
            {
                // This thread now owns the mutex. Re-read the store in case the previous process saved a key.
            }

            try
            {
                string? encoded = keys.Read();
                if (encoded is null && create)
                {
                    keys.Save(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
                    encoded = keys.Read();
                }

                byte[] key = new byte[32];
                if (encoded is null || !Convert.TryFromBase64String(encoded, key, out int size) || size != 32)
                {
                    throw Invalid();
                }

                return _key = key;
            }
            finally
            {
                mutex.ReleaseMutex();
            }
        }
    }

    private static StorageException Invalid() =>
        new("Couldn't unlock the saved document. Check your system keyring and your backup.");
}
