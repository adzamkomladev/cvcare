using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Paper;

/// <summary>PDFium calls this synchronously. A write failure must never unwind across native frames.</summary>
internal unsafe struct PdfSink
{
    private int _version;
    private delegate* unmanaged[Cdecl]<PdfSink*, void*, CULong, int> _write;
    private nint _file;
    private int _failed;

    public static void Save(nint document, FileStream file)
    {
        GCHandle handle = GCHandle.Alloc(file);
        try
        {
            PdfSink sink = new() { _version = 1, _write = &Write, _file = GCHandle.ToIntPtr(handle) };
            const uint SubsetNewFonts = 8;
            if (PdfEditing.Save(document, &sink, new CULong(SubsetNewFonts)) == 0 || sink._failed != 0)
            {
                throw new StorageException("Couldn't save the PDF. Check the destination and available disk space.");
            }
        }
        finally
        {
            handle.Free();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Write(PdfSink* sink, void* bytes, CULong size)
    {
        try
        {
            FileStream file = (FileStream)GCHandle.FromIntPtr(sink->_file).Target!;
            file.Write(new ReadOnlySpan<byte>(bytes, checked((int)size.Value)));
            return 1;
        }
        catch
        {
            sink->_failed = 1;
            return 0;
        }
    }
}
