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
    public Task<T?> ReadAsync(CancellationToken cancellation, Action<ApplicationSummary>? listed = null) =>
        ReadAsync(listed, migrate: false, cancellation);

    private Task UpgradeAsync(CancellationToken cancellation) => ReadAsync(null, migrate: true, cancellation);

    private async Task<T?> ReadAsync(Action<ApplicationSummary>? listed, bool migrate, CancellationToken cancellation)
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
                bool pause = !encrypted && data is Preferences original
                    && original.Discovery.Plans.Any(p => p.Hours != 0 && !p.Paused);
                if (pause && data is Preferences prefs)
                {
                    // A readable legacy document cannot grant consent for automatic searches.
                    data = (T)(object)(prefs with { Discovery = prefs.Discovery.PauseAll() });
                }

                folder.Documents.Record(path, encrypted, UpgradeAsync);
                if (migrate && !encrypted)
                {
                    if (document.Listing is { } listing && (data is not Domain.Applications.JobApplication job
                        || !listing.Matches(job)))
                    {
                        throw new StorageException("The application summary doesn't match the saved document.");
                    }

                    byte[] safe = pause ? JsonSerializer.SerializeToUtf8Bytes(document with { Data = data }, json) : bytes;
                    await PersistAsync(safe, bytes, cancellation);
                }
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

    public async Task WriteAsync(T data, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (data is Domain.Applications.JobApplication { Practice: { } sheet } && !DocumentChecks.Fits(sheet))
        {
            throw new StorageException("Shorten your answers to fit 32 KiB of practice notes. Your previous notes are safe.");
        }

        if (!DocumentChecks.Valid(data))
        {
            if (data is Preferences preferences && !DocumentChecks.Fits(preferences))
            {
                throw new StorageException("Saved advert checks or job details have reached 4 MiB. Clear old checks or corrections and try again. Your previous data is safe.");
            }

            throw new StorageException("Check for invalid or repeated entries. Nothing was saved.");
        }

        Document<T> document = new(CurrentVersion, data)
        {
            Listing = folder.Cipher is not null && data is Domain.Applications.JobApplication application
                ? ApplicationSummary.From(application) : null,
        };
        await PersistAsync(JsonSerializer.SerializeToUtf8Bytes(document, json), null, cancellation);
    }

    private async Task PersistAsync(byte[] plain, byte[]? original, CancellationToken cancellation)
    {
        // Written beside the real file and moved over it, so a crash halfway leaves the old one whole.
        string draft = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            byte[] bytes = folder.Cipher?.Protect(plain, Path.GetFileName(path)) ?? plain;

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

            if (original is not null)
            {
                byte[] staged = await File.ReadAllBytesAsync(draft, cancellation);
                byte[] verified = folder.Cipher!.Open(staged, Path.GetFileName(path));
                byte[] current = await File.ReadAllBytesAsync(path, cancellation);
                if (!verified.AsSpan().SequenceEqual(plain) || !current.AsSpan().SequenceEqual(original))
                {
                    throw new StorageException("Couldn't verify the migration. The original file has been left in place.");
                }
            }

            cancellation.ThrowIfCancellationRequested();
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
