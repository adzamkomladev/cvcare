using System.Runtime.InteropServices;
using System.Text;
using CvCare.Infrastructure.Pdf;

namespace CvCare.Infrastructure.Import;

/// <summary>On Unix PDFium can drop supplementary scalars in ActualText before it computes reading order.
/// Substitute one object replacement character in the in-memory page and expand only that object's slot.
/// The document is closed without saving. Ordinary pages use the normal bulk text reader.</summary>
internal static unsafe partial class PdfActualText
{
    public static bool Prepare(nint document, nint page, out Dictionary<nint, string>? spans)
    {
        spans = null;
        int count = Objects(page);
        if (count > 100_000)
        {
            return false;
        }

        int budget = 2_000_000;
        byte* slot = stackalloc byte[] { 0xFE, 0xFF, 0xFF, 0xFC };
        for (int i = 0; i < count; i++)
        {
            nint obj = ObjectAt(page, i);
            nint mark = Mark(obj, default);
            if (mark == 0 || GetBlob(mark, "ActualText", null, default, out CULong size) == 0 || size.Value < 6)
            {
                continue;
            }

            if (size.Value > (uint)budget)
            {
                return false;
            }

            budget -= (int)size.Value;
            byte[] bytes = new byte[(int)size.Value];
            fixed (byte* buffer = bytes)
            {
                if (GetBlob(mark, "ActualText", buffer, size, out CULong read) == 0 || read.Value != size.Value)
                {
                    return false;
                }
            }

            if (bytes[0] != 0xFE || bytes[1] != 0xFF)
            {
                continue;
            }

            string value = Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            if (!value.Any(char.IsSurrogate))
            {
                continue;
            }

            if (PdfLibrary.SetBlob(document, obj, mark, "ActualText", slot, new CULong(4)) == 0)
            {
                return false;
            }

            (spans ??= [])[obj] = value;
        }

        return true;
    }

    public static bool Append(nint text, int count, Dictionary<nint, string> spans, StringBuilder result)
    {
        for (int i = 0; i < count; i++)
        {
            uint code = Unicode(text, i);
            if (code == 0xFFFC && spans.TryGetValue(TextObject(text, i), out string? value))
            {
                result.Append(value);
            }
            else if (code != 0 && Rune.TryCreate((int)code, out Rune rune))
            {
                result.Append(rune);
            }

            if (result.Length > 100_000)
            {
                return false;
            }
        }

        result.AppendLine();
        return true;
    }

    [LibraryImport("pdfium", EntryPoint = "FPDFPage_CountObjects")]
    private static partial int Objects(nint page);
    [LibraryImport("pdfium", EntryPoint = "FPDFPage_GetObject")]
    private static partial nint ObjectAt(nint page, int index);
    [LibraryImport("pdfium", EntryPoint = "FPDFPageObj_GetMark")]
    private static partial nint Mark(nint obj, CULong index);
    [LibraryImport("pdfium", EntryPoint = "FPDFPageObjMark_GetParamBlobValue", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int GetBlob(nint mark, string key, byte* buffer, CULong length, out CULong read);
    [LibraryImport("pdfium", EntryPoint = "FPDFText_GetUnicode")]
    private static partial uint Unicode(nint text, int index);
    [LibraryImport("pdfium", EntryPoint = "FPDFText_GetTextObject")]
    private static partial nint TextObject(nint text, int index);
}
