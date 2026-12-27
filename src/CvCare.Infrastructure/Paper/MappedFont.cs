using System.Runtime.InteropServices;
using System.Text;
using CvCare.Application.Export;
using CvCare.Infrastructure.Pdf;

namespace CvCare.Infrastructure.Paper;

/// <summary>Assign a PDF character code to each glyph and source string used by this document.</summary>
internal sealed class MappedFont(Metrics metrics)
{
    private readonly Dictionary<char, uint> _plain = [];
    private readonly Dictionary<(uint Glyph, string Source), uint> _codes = [];
    private readonly Dictionary<(string Text, float Size), GlyphRun> _runs = [];

    public nint Handle { get; private set; }

    public void Include(PrintText text)
    {
        if (!text.Face.NeedsShaping)
        {
            foreach (char c in text.Text)
            {
                _plain.TryAdd(c, (uint)_plain.Count + 1);
            }

            return;
        }

        if (_runs.ContainsKey((text.Text, text.Size)))
        {
            return;
        }

        GlyphRun run = metrics.Shape(text.Text, text.Size);
        _runs.Add((text.Text, text.Size), run);
        foreach (Glyph glyph in run.Glyphs)
        {
            _codes.TryAdd((glyph.Id, glyph.Source), (uint)_codes.Count + 1);
        }
    }

    public unsafe bool SetPlain(nint obj, string text)
    {
        Span<uint> codes = text.Length <= 256 ? stackalloc uint[text.Length] : new uint[text.Length];
        for (int i = 0; i < text.Length; i++)
        {
            codes[i] = _plain[text[i]];
        }

        fixed (uint* data = codes)
        {
            return PdfEditing.SetCodes(obj, data, (nuint)codes.Length) != 0;
        }
    }

    public bool Load(nint document)
    {
        PdfCharacterMap map = new(_plain.Count + _codes.Count);
        foreach ((char c, uint code) in _plain)
        {
            map.Add(code, metrics.Glyph(c), [c]);
        }

        foreach (var ((glyph, source), code) in _codes)
        {
            // Keep decorative logo codes out of text copied from the PDF.
            map.Add(code, glyph, source.Length == 1 && ContactIcons.IsIcon(source[0]) ? " " : source);
        }

        Handle = map.Load(document, metrics.Data);
        return Handle != 0;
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
