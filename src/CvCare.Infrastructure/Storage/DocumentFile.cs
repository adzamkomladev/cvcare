using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Storage;

/// <summary>Reads and writes one JSON document. A write is whole or not at all, and a file that can't be read is
/// reported and left as it is, never replaced by an empty one.</summary>
internal sealed class DocumentFile<T>(string path, JsonTypeInfo<Document<T>> json, DataFolder folder, Func<T, bool>? matches = null)
    where T : class
{
    private const int CurrentVersion = 1;

    /// <summary>The data, or null when there is no file yet.</summary>
    public async Task<T?> ReadAsync(CancellationToken cancellation, Action<ApplicationSummary>? listed = null)
    {
        try
        {
            byte[] bytes = await File.ReadAllBytesAsync(path, cancellation);
            bool encrypted = DocumentCipher.Encrypted(bytes);
            if (encrypted)
            {
                bytes = folder.Cipher?.Open(bytes, Path.GetFileName(path)) ?? throw new StorageException("Locked document.");
                if (listed is not null && JsonSerializer.Deserialize(bytes, StorageJson.Default.ListingHeader)
                    is { Version: CurrentVersion, Listing: { } summary })
                {
                    listed(summary);
                    folder.Documents.Record(path, true, UpgradeAsync);
                    return null;
                }
            }

            Document<T>? document = JsonSerializer.Deserialize(bytes, json);
            T data = document switch
            {
                { Version: CurrentVersion } when DocumentChecks.Valid(document.Data) && matches?.Invoke(document.Data) != false
                    => document.Data,
                { Version: > CurrentVersion } => throw new StorageException($"{path} was saved by a newer CvCare."),
                _ => throw new StorageException($"{path} isn't a CvCare document."),
            };
            if (folder.Cipher is not null)
            {
                folder.Documents.Record(path, encrypted, UpgradeAsync);
            }

            return data;
        }
        catch (Exception missing) when (missing is FileNotFoundException or DirectoryNotFoundException)
        {
            folder.Documents.Forget(path);
            return null;
        }
        catch (Exception problem) when (problem is JsonException or IOException or UnauthorizedAccessException)
        {
            throw new StorageException($"{path} couldn't be read. It has been left as it is.", problem);
        }
    }

    private async Task UpgradeAsync(CancellationToken cancellation)
    {
        if (await ReadAsync(cancellation) is { } data)
        {
            await WriteAsync(data, cancellation);
            if (await ReadAsync(cancellation) is null)
            {
                throw new StorageException("The encrypted document could not be verified.");
            }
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
            Document<T> document = new(CurrentVersion, data)
            {
                Listing = folder.Cipher is not null && data is Domain.Applications.JobApplication application
                    ? ApplicationSummary.From(application) : null,
            };
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(document, json);
            if (folder.Cipher is { } cipher)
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
            if (folder.Cipher is not null)
            {
                folder.Documents.Record(path, true, UpgradeAsync);
            }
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
