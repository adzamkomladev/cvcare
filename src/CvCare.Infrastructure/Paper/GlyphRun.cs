using CushtyUI.Text.Fonts;

namespace CvCare.Infrastructure.Paper;

/// <summary>Visual glyphs and the original UTF-16 clusters needed by a PDF reader to recover the text.</summary>
internal sealed record GlyphRun(Glyph[] Glyphs, float Width)
{
    public static GlyphRun Create(ShapingFont font, string text, float size)
    {
        ShapingBuffer buffer = new();
        buffer.AddUtf16(text, 0, text.Length);
        buffer.GuessSegmentProperties();
        buffer.RemoveJoinedIgnorables = true;
        TextShaper.Shape(font, buffer, default);
        float scale = size / font.UnitsPerEm;
        bool rtl = buffer.Direction == ShapingDirection.RightToLeft;
        Glyph[] glyphs = new Glyph[buffer.Count];
        bool singleUnits = !rtl && text.Length == glyphs.Length && !text.Any(char.IsSurrogate);
        int pen = 0;
        for (int i = 0; i < glyphs.Length; i++)
        {
            int cluster = buffer.Cluster(i);
            int next = rtl ? i - 1 : i + 1;
            int end = (uint)next < (uint)glyphs.Length ? buffer.Cluster(next) : text.Length;
            // A reordered syllable may have multiple glyphs for the same cluster. Preserve logical order
            // when there is a one-to-one mapping, even when the displayed vowel comes first.
            string source = singleUnits
                ? text[i].ToString() : end > cluster ? text[cluster..end] : "";
            glyphs[i] = new Glyph(buffer.Glyph(i), source, (pen + buffer.XOffset(i)) * scale, buffer.YOffset(i) * scale);
            pen += buffer.XAdvance(i);
        }

        return new GlyphRun(glyphs, pen * scale);
    }
}

internal readonly record struct Glyph(uint Id, string Source, float X, float Y);
