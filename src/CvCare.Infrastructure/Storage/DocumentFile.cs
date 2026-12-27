using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Storage;

/// <summary>Reads and writes one JSON document. A write is whole or not at all, and a file that can't be read is
/// reported and left as it is, never replaced by an empty one.</summary>
internal sealed class DocumentFile<T>(string path, JsonTypeInfo<Document<T>> json)
    where T : class
{
    private const int CurrentVersion = 1;

    /// <summary>The data, or null when there is no file yet.</summary>
    public async Task<T?> ReadAsync(CancellationToken cancellation)
    {
        try
        {
            await using FileStream stream = File.OpenRead(path);
            Document<T>? document = await JsonSerializer.DeserializeAsync(stream, json, cancellation);
            return document switch
            {
                { Version: CurrentVersion } => document.Data,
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
        // Written beside the real file and moved over it, so a crash halfway leaves the old one whole.
        string draft = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await using (FileStream stream = File.Create(draft))
            {
                await JsonSerializer.SerializeAsync(stream, new Document<T>(CurrentVersion, data), json, cancellation);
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
