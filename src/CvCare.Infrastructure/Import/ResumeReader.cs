using System.IO.Compression;
using System.Text;
using System.Xml;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Import;

public sealed class ResumeReader : IResumeReader
{
    private const int Limit = 100_000;

    public Task<ReadResult> ReadAsync(string path, CancellationToken cancellation) =>
        Task.Run(() => Read(path, cancellation), cancellation);

    private static ReadResult Read(string path, CancellationToken cancellation)
    {
        try
        {
            using FileStream file = File.OpenRead(path);
            if (file.Length > 12_000_000)
            {
                return new ReadFailure("Choose a file under 12 MB.");
            }

            string? text;
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".txt" or ".md":
                    using (StreamReader reader = new(file, new UTF8Encoding(false, true)))
                    {
                        StringBuilder result = new();
                        char[] buffer = new char[4096];
                        while (result.Length <= Limit && reader.Read(buffer) is > 0 and int count)
                        {
                            cancellation.ThrowIfCancellationRequested();
                            result.Append(buffer, 0, count);
                        }

                        text = result.Length <= Limit ? result.ToString() : null;
                    }

                    break;
                case ".docx":
                    text = WordText(file, cancellation);
                    break;
                case ".pdf":
                    byte[] bytes = new byte[file.Length];
                    file.ReadExactly(bytes);
                    text = PdfText.Read(bytes, cancellation);
                    break;
                default:
                    return new ReadFailure("Choose a PDF, DOCX, TXT or Markdown file.");
            }

            cancellation.ThrowIfCancellationRequested();
            return string.IsNullOrWhiteSpace(text) || text.Length > Limit || text.Contains('\0')
                ? new ReadFailure("No usable text found. Paste a shorter copy or use a text-based document.")
                : new SourceText(text);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or XmlException
            or UnauthorizedAccessException or ArgumentException or DllNotFoundException)
        {
            return new ReadFailure("Couldn't read that document. Try pasting the text instead.");
        }
    }

    private static string? WordText(Stream file, CancellationToken cancellation)
    {
        using ZipArchive archive = new(file, ZipArchiveMode.Read);
        if (archive.Entries.Count > 2048 || archive.GetEntry("word/document.xml") is not { Length: <= 4_000_000 } entry)
        {
            return null;
        }

        using Stream xml = entry.Open();
        using XmlReader reader = XmlReader.Create(xml, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 4_000_000,
        });
        StringBuilder text = new();
        int paragraph = -1;
        while (reader.Read())
        {
            cancellation.ThrowIfCancellationRequested();
            if (reader.Depth > 128 || text.Length > Limit)
            {
                return null;
            }

            if (reader.NamespaceURI is not ("http://schemas.openxmlformats.org/wordprocessingml/2006/main"
                or "http://purl.oclc.org/ooxml/wordprocessingml/main"))
            {
                continue;
            }

            if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == paragraph)
            {
                paragraph = -1;
            }

            if (reader.NodeType != XmlNodeType.Element || reader.IsEmptyElement && reader.LocalName == "p")
            {
                continue;
            }

            switch (reader.LocalName)
            {
                case "p":
                    if (text.Length > 0)
                    {
                        text.Append('\n');
                    }

                    paragraph = reader.Depth;
                    break;
                case "t" when paragraph >= 0:
                    text.Append(reader.ReadString());
                    break;
                case "br" or "cr" when paragraph >= 0:
                    text.Append('\n');
                    break;
                case "tab" when paragraph >= 0:
                    text.Append('\t');
                    break;
            }
        }

        return text.Length <= Limit ? text.ToString() : null;
    }
}
