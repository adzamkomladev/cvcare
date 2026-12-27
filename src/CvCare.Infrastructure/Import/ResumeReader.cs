using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Import;

public sealed class ResumeReader : IResumeReader
{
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
                        text = reader.ReadToEnd();
                    }

                    break;
                case ".docx":
                    text = WordText(file);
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
            return string.IsNullOrWhiteSpace(text) || text.Length > 100_000 || text.Contains('\0')
                ? new ReadFailure("No usable text found. Paste a shorter copy or use a text-based document.")
                : new SourceText(text);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or XmlException
            or UnauthorizedAccessException or ArgumentException or DllNotFoundException)
        {
            return new ReadFailure("Couldn't read that document. Try pasting the text instead.");
        }
    }

    private static string? WordText(Stream file)
    {
        using ZipArchive archive = new(file, ZipArchiveMode.Read);
        if (archive.GetEntry("word/document.xml") is not { Length: <= 4_000_000 } entry)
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
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        XDocument document = XDocument.Load(reader);
        return string.Join('\n', document.Descendants(w + "p").Select(p =>
            string.Concat(p.Descendants(w + "t").Select(t => t.Value))));
    }
}
