using System.Runtime.InteropServices;

namespace CvCare.Infrastructure.Paper;

/// <summary>PDFium 152 edit and save API. Object handles transfer to the page on insertion.</summary>
internal static unsafe partial class PdfEditing
{
    [LibraryImport("pdfium", EntryPoint = "FPDF_CreateNewDocument")]
    internal static partial nint Create();
    [LibraryImport("pdfium", EntryPoint = "FPDFPage_New")]
    internal static partial nint Page(nint document, int index, double width, double height);
    [LibraryImport("pdfium", EntryPoint = "FPDFText_LoadFont")]
    internal static partial nint LoadFont(nint document, byte* bytes, uint length, int type, int cid);
    [LibraryImport("pdfium", EntryPoint = "FPDFText_LoadCidType2Font", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint LoadMapped(nint document, byte* bytes, uint length, string unicode, byte* ids, uint size);
    [LibraryImport("pdfium", EntryPoint = "FPDFText_SetCharcodes")]
    internal static partial int SetCodes(nint obj, uint* codes, nuint count);
    [LibraryImport("pdfium", EntryPoint = "FPDFPageObj_AddMark", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint Mark(nint obj, string name);
    [LibraryImport("pdfium", EntryPoint = "FPDFPageObj_AddExistingMark")]
    internal static partial int AddMark(nint obj, nint mark);
    [LibraryImport("pdfium", EntryPoint = "FPDFFont_Close")]
    internal static partial void CloseFont(nint font);
    [LibraryImport("pdfium", EntryPoint = "FPDFPageObj_CreateTextObj")]
    internal static partial nint Text(nint document, nint font, float size);
    [LibraryImport("pdfium", EntryPoint = "FPDFText_SetText", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int SetText(nint obj, string text);
    [LibraryImport("pdfium", EntryPoint = "FPDFText_SetPositions")]
    internal static partial int SetPositions(nint obj, float* positions, nuint count);
    [LibraryImport("pdfium", EntryPoint = "FPDFPageObj_SetMatrix")]
    internal static partial int SetMatrix(nint obj, float* matrix);
    [LibraryImport("pdfium", EntryPoint = "FPDFPageObj_CreateNewRect")]
    internal static partial nint Rectangle(float x, float y, float width, float height);
    [LibraryImport("pdfium", EntryPoint = "FPDFPath_SetDrawMode")]
    internal static partial int SetMode(nint obj, int fill, int stroke);
    [LibraryImport("pdfium", EntryPoint = "FPDFPageObj_SetFillColor")]
    internal static partial int SetColor(nint obj, uint red, uint green, uint blue, uint alpha);
    [LibraryImport("pdfium", EntryPoint = "FPDFPage_InsertObject")]
    internal static partial int Insert(nint page, nint obj);
    [LibraryImport("pdfium", EntryPoint = "FPDFPageObj_Destroy")]
    internal static partial void Destroy(nint obj);
    [LibraryImport("pdfium", EntryPoint = "FPDFPage_GenerateContent")]
    internal static partial int Generate(nint page);
    [LibraryImport("pdfium", EntryPoint = "FPDF_SaveAsCopy")]
    internal static partial int Save(nint document, void* writer, CULong flags);
}
