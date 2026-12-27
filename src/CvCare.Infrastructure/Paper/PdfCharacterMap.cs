using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Paper;

/// <summary>Identity-H uses two-byte character codes. Code zero is reserved for the missing glyph.
/// Give PDFium only the glyphs on the pages so it needn't build widths for the entire typeface.</summary>
internal sealed class PdfCharacterMap(int count)
{
    private readonly byte[] _ids = new byte[2 * (count + 1)];
    private readonly StringBuilder _unicode = new StringBuilder(320 + count * 14)
        .AppendLine("/CIDInit /ProcSet findresource begin 12 dict begin begincmap")
        .AppendLine("/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def")
        .AppendLine("/CMapName /Adobe-Identity-UCS def /CMapType 2 def")
        .AppendLine("1 begincodespacerange <0000> <FFFF> endcodespacerange");

    private int _written;

    public void Add(uint code, uint glyph, ReadOnlySpan<char> source)
    {
        if (glyph is 0 or > ushort.MaxValue || code is 0 or > ushort.MaxValue)
        {
            throw new StorageException("Couldn't encode all the characters in this PDF.");
        }

        BinaryPrimitives.WriteUInt16BigEndian(_ids.AsSpan((int)code * 2), (ushort)glyph);
        if (_written % 100 == 0)
        {
            _unicode.Append(Math.Min(100, count - _written)).AppendLine(" beginbfchar");
        }

        // Emit only hexadecimal UTF-16BE, never raw document text in a CMap program.
        _unicode.Append(CultureInfo.InvariantCulture, $"<{code:X4}> <");
        foreach (char c in source)
        {
            _unicode.Append(CultureInfo.InvariantCulture, $"{(int)c:X4}");
        }

        _unicode.Append(">\n");
        _written++;
        if (_written % 100 == 0 || _written == count)
        {
            _unicode.AppendLine("endbfchar");
        }
    }

    public unsafe nint Load(nint document, ReadOnlySpan<byte> data)
    {
        _unicode.AppendLine("endcmap CMapName currentdict /CMap defineresource pop end end");
        fixed (byte* bytes = data, map = _ids)
        {
            return PdfEditing.LoadMapped(document, bytes, (uint)data.Length, _unicode.ToString(), map, (uint)_ids.Length);
        }
    }
}
