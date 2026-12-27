using System.Runtime.InteropServices;
using System.Text;
using CvCare.Infrastructure.Pdf;

namespace CvCare.Infrastructure.Import;

/// <summary>PDFium needs the entire file pinned until the document is closed. Serialize access to its global state.</summary>
internal static partial class PdfText
{
    public static unsafe string? Read(byte[] bytes, CancellationToken cancellation)
    {
        lock (PdfLibrary.Gate)
        {
            fixed (byte* data = bytes)
            {
                PdfLibrary.Init();
                nint document = Open(data, bytes.Length, 0);
                try
                {
                    int count = document == 0 ? 0 : Pages(document);
                    if (count is < 1 or > 50)
                    {
                        return null;
                    }

                    StringBuilder text = new();
                    for (int i = 0; i < count; i++)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        if (!Append(document, i, text))
                        {
                            return null;
                        }
                    }

                    return text.ToString();
                }
                finally
                {
                    if (document != 0)
                    {
                        PdfLibrary.Close(document);
                    }

                    PdfLibrary.Destroy();
                }
            }
        }
    }

    private static unsafe bool Append(nint document, int index, StringBuilder result)
    {
        nint page = Load(document, index);
        if (page == 0)
        {
            return false;
        }

        nint text = 0;
        try
        {
            Dictionary<nint, string>? spans = null;
            if ((OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()) && !PdfActualText.Prepare(document, page, out spans))
            {
                return false;
            }

            text = LoadText(page);
            int count = text == 0 ? -1 : Count(text);
            if (count < 0 || count > 100_000 - result.Length)
            {
                return false;
            }

            if (spans is not null)
            {
                return PdfActualText.Append(text, count, spans, result);
            }

            char[] buffer = new char[2 * count + 2];
            fixed (char* start = buffer)
            {
                int length = GetText(text, 0, count, start);
                result.Append(buffer, 0, Math.Max(0, length - 1)).AppendLine();
            }

            return true;
        }
        finally
        {
            if (text != 0)
            {
                CloseText(text);
            }

            PdfLibrary.ClosePage(page);
        }
    }

    [LibraryImport("pdfium", EntryPoint = "FPDF_LoadMemDocument")]
    private static unsafe partial nint Open(byte* data, int length, nint password);
    [LibraryImport("pdfium", EntryPoint = "FPDF_GetPageCount")]
    private static partial int Pages(nint document);
    [LibraryImport("pdfium", EntryPoint = "FPDF_LoadPage")]
    private static partial nint Load(nint document, int index);
    [LibraryImport("pdfium", EntryPoint = "FPDFText_LoadPage")]
    private static partial nint LoadText(nint page);
    [LibraryImport("pdfium", EntryPoint = "FPDFText_CountChars")]
    private static partial int Count(nint text);
    [LibraryImport("pdfium", EntryPoint = "FPDFText_GetText")]
    private static unsafe partial int GetText(nint text, int start, int count, char* output);
    [LibraryImport("pdfium", EntryPoint = "FPDFText_ClosePage")]
    private static partial void CloseText(nint text);
}
