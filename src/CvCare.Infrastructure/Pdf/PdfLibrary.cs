using System.Runtime.InteropServices;

namespace CvCare.Infrastructure.Pdf;

/// <summary>Import and export share PDFium's process-wide lifetime. Hold the gate from Init through Destroy.</summary>
internal static partial class PdfLibrary
{
    public static Lock Gate { get; } = new();

    [LibraryImport("pdfium", EntryPoint = "FPDF_InitLibrary")]
    internal static partial void Init();
    [LibraryImport("pdfium", EntryPoint = "FPDF_DestroyLibrary")]
    internal static partial void Destroy();
    [LibraryImport("pdfium", EntryPoint = "FPDF_CloseDocument")]
    internal static partial void Close(nint document);
    [LibraryImport("pdfium", EntryPoint = "FPDF_ClosePage")]
    internal static partial void ClosePage(nint page);
    [LibraryImport("pdfium", EntryPoint = "FPDFPageObjMark_SetBlobParam", StringMarshalling = StringMarshalling.Utf8)]
    internal static unsafe partial int SetBlob(nint document, nint obj, nint mark, string key, byte* bytes, CULong length);
}
