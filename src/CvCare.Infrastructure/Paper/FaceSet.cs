using System.Text;
using CushtyUI.Text.Fonts;
using CvCare.Application.Export;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Paper;

/// <summary>Measure unhinted advances in font units, independent of the display's DPI. The PDF embeds these bytes.</summary>
internal sealed class FaceSet(string folder)
{
    private readonly Lazy<Metrics>[] _faces =
        [.. Enum.GetValues<PrintFace>().Select(face => new Lazy<Metrics>(() =>
            Load(Path.Combine(folder, face.FileName))))];

    private static Metrics Load(string path)
    {
        try
        {
            return new Metrics(File.ReadAllBytes(path));
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new StorageException("Couldn't open a CV font. Please reinstall CV Care.", problem);
        }
    }

    public Metrics this[PrintFace face] => _faces[(int)face].Value;
    public PrintFont Font(PrintFace face, float size) => new(this[face], size);
}

internal sealed class Metrics(byte[] bytes)
{
    private readonly FontFace _font = FontFace.Open(bytes, 0, out _)
        ?? throw new StorageException("Couldn't read a CV font. Please reinstall CV Care.");
    private readonly FontGlyphOutline _outline = new();
    private readonly Dictionary<int, int> _advances = [];
    private readonly Lock _gate = new();

    public ReadOnlySpan<byte> Data => bytes;
    public float Width(string text, float size, Span<float> positions = default, bool exporting = false)
    {
        lock (_gate)
        {
            long width = 0;
            int index = 0;
            foreach (Rune rune in text.EnumerateRunes())
            {
                if (exporting && (rune.Value == 0 || !rune.IsBmp || _font.GlyphIndex((uint)rune.Value) == 0))
                {
                    throw new StorageException($"The PDF font can't display U+{rune.Value:X4}. Replace this character before exporting.");
                }

                if (exporting && index > 0)
                {
                    positions[index - 1] = width * size / _font.UnitsPerEm;
                }

                index++;
                width += Advance(rune.Value);
            }

            return width * size / _font.UnitsPerEm;
        }
    }

    private int Advance(int code)
    {
        if (_advances.TryGetValue(code, out int advance))
        {
            return advance;
        }

        uint glyph = _font.GlyphIndex((uint)code);
        if (_font.LoadGlyph(glyph, _outline) != FontError.None)
        {
            throw new StorageException("Couldn't measure the CV font.");
        }

        return _advances[code] = (int)_outline.HorizontalAdvance;
    }
}

internal sealed class PrintFont(Metrics metrics, float size)
{
    public float Size { get; } = size;
    public float MeasureText(string text) => metrics.Width(text, Size);
}
