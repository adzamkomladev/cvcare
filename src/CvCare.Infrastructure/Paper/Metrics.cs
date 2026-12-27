using System.Text;
using CushtyUI.Text.Fonts;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Paper;

/// <summary>A face is shared across plans. The outline, coverage cache and shaper are mutable.</summary>
internal sealed class Metrics(byte[] bytes)
{
    private readonly FontFace _font = FontFace.Open(bytes, 0, out _)
        ?? throw new StorageException("Couldn't read a CV font. Please reinstall CV Care.");
    private readonly FontGlyphOutline _outline = new();
    private readonly Dictionary<int, int> _advances = [];
    private readonly Lock _gate = new();
    private ShapingFont? _shaper;

    public ReadOnlySpan<byte> Data => bytes;

    public uint Glyph(char code)
    {
        lock (_gate)
        {
            return _font.GlyphIndex(code);
        }
    }

    public bool Covers(ReadOnlySpan<char> text)
    {
        lock (_gate)
        {
            foreach (Rune rune in text.EnumerateRunes())
            {
                if (rune.Value is not (0x200D or 0xFE0E or 0xFE0F) && _font.GlyphIndex((uint)rune.Value) == 0)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public GlyphRun Shape(string text, float size)
    {
        lock (_gate)
        {
            return GlyphRun.Create(_shaper ??= new ShapingFont(_font), text, size);
        }
    }

    // The original typesetter uses unhinted nominal advances. Keep them for the four primary faces.
    public bool Measure(ReadOnlySpan<char> text, float size, out float width, Span<float> positions = default)
    {
        lock (_gate)
        {
            long units = 0;
            width = 0;
            for (int i = 0; i < text.Length; i++)
            {
                int code = text[i];
                if (code is < 32 or >= 0x590 and <= 0x8FF or >= 0xD800 and <= 0xDFFF
                    or 0xFE0E or 0xFE0F or 0x200D or 0xFFFD)
                {
                    return false;
                }

                if (!_advances.TryGetValue(code, out int advance))
                {
                    uint glyph = _font.GlyphIndex((uint)code);
                    if (glyph == 0 || _font.LoadGlyph(glyph, _outline) != FontError.None)
                    {
                        return false;
                    }

                    _advances[code] = advance = (int)_outline.HorizontalAdvance;
                }

                if (!positions.IsEmpty && i > 0)
                {
                    positions[i - 1] = units * size / _font.UnitsPerEm;
                }

                units += advance;
            }

            width = units * size / _font.UnitsPerEm;
            return true;
        }
    }
}
