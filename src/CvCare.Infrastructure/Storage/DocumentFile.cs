using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Storage;

/// <summary>Reads and writes one JSON document. A write is whole or not at all, and a file that can't be read is
/// reported and left as it is, never replaced by an empty one.</summary>
internal sealed class DocumentFile<T>(string path, JsonTypeInfo<Document<T>> json, DocumentCipher? cipher)
    where T : class
{
    private const int CurrentVersion = 1;

    /// <summary>The data, or null when there is no file yet.</summary>
    public async Task<T?> ReadAsync(CancellationToken cancellation)
    {
        try
        {
            byte[] bytes = await File.ReadAllBytesAsync(path, cancellation);
            if (DocumentCipher.Encrypted(bytes))
            {
                bytes = cipher?.Open(bytes, Path.GetFileName(path)) ?? throw new StorageException("Locked document.");
            }

            Document<T>? document = JsonSerializer.Deserialize(bytes, json);
            return document switch
            {
                { Version: CurrentVersion } when DocumentChecks.Valid(document.Data) => document.Data,
                { Version: > CurrentVersion } => throw new StorageException($"{path} was saved by a newer CvCare."),
                _ => throw new StorageException($"{path} isn't a CvCare document."),
            };
        }
        catch (Exception missing) when (missing is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception problem) when (problem is JsonException or IOException or UnauthorizedAccessException)
        {
            throw new StorageException($"{path} couldn't be read. It has been left as it is.", problem);
        }
    }

    public async Task WriteAsync(T data, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (!DocumentChecks.Valid(data))
        {
            throw new StorageException("Check for invalid or repeated entries. Nothing was saved.");
        }

        // Written beside the real file and moved over it, so a crash halfway leaves the old one whole.
        string draft = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new Document<T>(CurrentVersion, data), json);
            if (cipher is not null)
            {
                bytes = cipher.Protect(bytes, Path.GetFileName(path));
            }

            string directory = Path.GetDirectoryName(path)!;
            FileStreamOptions options = new() { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (OperatingSystem.IsWindows())
            {
                Directory.CreateDirectory(directory);
            }
            else
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                Directory.CreateDirectory(directory, options.UnixCreateMode.Value | UnixFileMode.UserExecute);
            }

            await using (FileStream stream = new(draft, options))
            {
                await stream.WriteAsync(bytes, cancellation);
                stream.Flush(flushToDisk: true);
            }

            File.Move(draft, path, overwrite: true);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new StorageException($"{path} couldn't be saved.", problem);
        }
        finally
        {
            DeleteDraft(draft);
        }
    }

    private static void DeleteDraft(string draft)
    {
        try
        {
            File.Delete(draft);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            // A leftover draft is harmless, and must not hide why the save itself failed.
        }
    }
}
