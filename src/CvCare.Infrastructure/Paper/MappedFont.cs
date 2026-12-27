using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Infrastructure.Pdf;

namespace CvCare.Infrastructure.Paper;

/// <summary>A PDF character code identifies both the drawn glyph and its original text. Only used for shaped runs.</summary>
internal sealed class MappedFont(Metrics metrics)
{
    private readonly Dictionary<(uint Glyph, string Source), uint> _codes = [];
    private readonly Dictionary<(string Text, float Size), GlyphRun> _runs = [];

    public void Include(PrintText text)
    {
        if (_runs.ContainsKey((text.Text, text.Size)))
        {
            return;
        }

        GlyphRun run = metrics.Shape(text.Text, text.Size);
        _runs.Add((text.Text, text.Size), run);
        foreach (Glyph glyph in run.Glyphs)
        {
            if (glyph.Id is 0 or > ushort.MaxValue || _codes.Count >= ushort.MaxValue)
            {
                throw new StorageException("Couldn't encode all the characters in this PDF.");
            }

            _codes.TryAdd((glyph.Id, glyph.Source), (uint)_codes.Count + 1);
        }
    }

    public unsafe nint Load(nint document)
    {
        // Identity-H uses two-byte character codes. Code zero is reserved for the missing glyph.
        byte[] ids = new byte[2 * (_codes.Count + 1)];
        StringBuilder cmap = new();
        cmap.AppendLine("/CIDInit /ProcSet findresource begin 12 dict begin begincmap")
            .AppendLine("/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def")
            .AppendLine("/CMapName /Adobe-Identity-UCS def /CMapType 2 def")
            .AppendLine("1 begincodespacerange <0000> <FFFF> endcodespacerange");
        foreach (var group in _codes.Chunk(100))
        {
            cmap.Append(group.Length).AppendLine(" beginbfchar");
            foreach (var ((glyph, source), code) in group)
            {
                BinaryPrimitives.WriteUInt16BigEndian(ids.AsSpan((int)code * 2), (ushort)glyph);
                // Emit only hexadecimal UTF-16BE, never raw document text in a CMap program.
                string hex = Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(source));
                cmap.Append(CultureInfo.InvariantCulture, $"<{code:X4}> <{hex}>\n");
            }

            cmap.AppendLine("endbfchar");
        }

        cmap.AppendLine("endcmap CMapName currentdict /CMap defineresource pop end end");
        ReadOnlySpan<byte> data = metrics.Data;
        fixed (byte* bytes = data, map = ids)
        {
            return PdfEditing.LoadMapped(document, bytes, (uint)data.Length, cmap.ToString(), map, (uint)ids.Length);
        }
    }

    // The font subsetter rewrites ToUnicode and can lose multi-unit mappings. Preserve the original
    // logical string in a single ActualText span, including across glyphs with separate baselines.
    public unsafe bool Mark(nint document, nint obj, PrintText text, ref nint mark)
    {
        if (mark != 0)
        {
            return PdfEditing.AddMark(obj, mark) != 0;
        }

        if (!_runs[(text.Text, text.Size)].Glyphs.Any(g => g.Source.Length != 1))
        {
            return true;
        }

        mark = PdfEditing.Mark(obj, "Span");
        byte[] data = Encoding.BigEndianUnicode.GetBytes("\uFEFF" + text.Text);
        fixed (byte* bytes = data)
        {
            return mark != 0 && PdfLibrary.SetBlob(document, obj, mark, "ActualText", bytes, new CULong((uint)data.Length)) != 0;
        }
    }

    public IEnumerable<PositionedText> Pieces(PrintText text)
    {
        Glyph[] glyphs = _runs[(text.Text, text.Size)].Glyphs;
        for (int start = 0; start < glyphs.Length;)
        {
            Glyph origin = glyphs[start];
            int end = start + 1;
            while (end < glyphs.Length && glyphs[end].Y == origin.Y)
            {
                end++;
            }

            uint[] codes = new uint[end - start];
            float[] positions = new float[codes.Length - 1];
            for (int i = start; i < end; i++)
            {
                Glyph glyph = glyphs[i];
                codes[i - start] = _codes[(glyph.Id, glyph.Source)];
                if (i > start)
                {
                    positions[i - start - 1] = glyph.X - origin.X;
                }
            }

            yield return new PositionedText(origin.X, origin.Y, codes, positions);
            start = end;
        }
    }
}

internal sealed record PositionedText(float X, float Y, uint[] Codes, float[] Positions)
{
    public unsafe bool Set(nint obj, float x, float baseline)
    {
        float* matrix = stackalloc float[] { 1, 0, 0, 1, x + X, baseline + Y };
        fixed (uint* codes = Codes)
        fixed (float* positions = Positions)
        {
            return PdfEditing.SetCodes(obj, codes, (nuint)Codes.Length) != 0
                && (Positions.Length == 0 || PdfEditing.SetPositions(obj, positions, (nuint)Positions.Length) != 0)
                && PdfEditing.SetMatrix(obj, matrix) != 0;
        }
    }
}
