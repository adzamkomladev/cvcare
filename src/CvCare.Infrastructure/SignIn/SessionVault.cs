using System.Text.Json;
using CvCare.Application.Ports;
using CvCare.Infrastructure.Security;

namespace CvCare.Infrastructure.SignIn;

/// <summary>Windows generic credentials have a size limit. Publish the new set only once every piece is saved.</summary>
internal static class SessionVault
{
    private static ApiKeyStore Pointer => new(null, "CvCare/ChatGPT/active");
    public static bool HasSession => Pointer.Source == ApiKeySource.Saved;
    private static ApiKeyStore Piece(string id, int index) => new(null, $"CvCare/ChatGPT/{id}/{index}");

    public static string Host()
    {
        ApiKeyStore store = new(null, "CvCare/ChatGPT/host");
        if (store.Read() is { Length: > 0 } host)
        {
            return host;
        }

        string value = $"urn:uuid:{Guid.NewGuid()}";
        store.Save(value);
        return value;
    }

    public static Session? Read()
    {
        if (Pointer.Read() is not { } id)
        {
            return null;
        }

        string json = string.Concat(Enumerable.Range(0, Count(id)).Select(i => Piece(id, i).Read()
            ?? throw new StorageException("The session is incomplete. Sign in again.")));
        return JsonSerializer.Deserialize(json, AuthJson.Default.Session);
    }

    public static void Save(Session? session)
    {
        string? last = Pointer.Read();
        if (session is null)
        {
            Pointer.Delete();
        }
        else
        {
            string json = JsonSerializer.Serialize(session, AuthJson.Default.Session);
            int count = (json.Length + 1999) / 2000;
            if (count > 32)
            {
                throw new StorageException("This account token is too large for the keyring.");
            }

            string id = $"{Guid.NewGuid():N}-{count}";
            for (int i = 0; i < count; i++)
            {
                Piece(id, i).Save(json[(i * 2000)..Math.Min(json.Length, (i + 1) * 2000)]);
            }

            Pointer.Save(id);
        }

        if (last is not null)
        {
            for (int i = 0; i < Count(last); i++)
            {
                Piece(last, i).Delete();
            }
        }
    }

    private static int Count(string id) => id.Length is 34 or 35 && int.TryParse(id.AsSpan(33), out int count)
        && count is > 0 and <= 32 ? count : throw new StorageException("Can't read the session. Sign in again.");
}
