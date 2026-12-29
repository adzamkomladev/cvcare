using System.Globalization;
using System.Text;
using CushtyUI.Text.Unicode;
using CvCare.Application.Export;

namespace CvCare.Infrastructure.Paper;

/// <summary>Keep each grapheme together. Only split a line when the primary face cannot set it on its own.</summary>
internal sealed class PrintFont(FaceSet faces, PrintFace primary, float size)
{
    public float Size { get; } = size;
    public string? Problem { get; private set; }

    public float MeasureText(ReadOnlySpan<char> text) => faces[primary].Measure(text, Size, out float width)
        ? width : Runs(text.ToString()).Sum(r => r.Width);

    public void Place(List<PrintText> output, PrintText line)
    {
        if (faces[primary].Measure(line.Text, Size, out _))
        {
            output.Add(line);
            return;
        }

        float left = line.X;
        foreach (Run run in Runs(line.Text))
        {
            output.Add(line with { Face = run.Face, Text = run.Text, X = left, Width = run.Width });
            left += run.Width;
        }
    }

    private List<Run> Runs(string text)
    {
        List<Run> runs = [];
        uint[] codes = [.. text.EnumerateRunes().Select(r => (uint)r.Value)];
        sbyte[] levels = new sbyte[codes.Length];
        BidiResolver resolver = new();
        resolver.ResolveParagraph(codes, BidiDirection.FirstStrong, levels, out _);
        int start = 0, code = 0;
        PrintFace current = primary;
        sbyte level = 0;
        for (int i = 0; i < text.Length;)
        {
            int length = StringInfo.GetNextTextElementLength(text, i);
            ReadOnlySpan<char> part = text.AsSpan(i, length);
            PrintFace face = Choose(part);
            // Keep spaces inside one script in the same text object. Splitting a right-to-left phrase
            // into separate words can cause PDF readers to extract the words in visual order.
            if (part is " " && i + 1 < text.Length && (current == PrintFace.Devanagari
                && text[i + 1] is >= '\u0900' and <= '\u097F' || current == PrintFace.Extended
                && text[i + 1] is >= '\u0590' and <= '\u08FF'))
            {
                face = current;
            }

            if (i > start && (current != face || levels[code] != level))
            {
                Append(i);
            }

            current = face;
            level = levels[code];
            foreach (Rune _ in part.EnumerateRunes())
            {
                code++;
            }

            i += length;
        }

        Append(text.Length);
        // Reverse contiguous runs by descending embedding level (Unicode bidi rule L2).
        for (int depth = levels.Max(); depth > 0; depth--)
        {
            for (int i = 0; i < runs.Count;)
            {
                int end = i;
                while (end < runs.Count && runs[end].Level >= depth)
                {
                    end++;
                }

                runs.Reverse(i, end - i);
                i = end + 1;
            }
        }

        return runs;

        void Append(int end)
        {
            string part = text[start..end];
            Metrics metrics = faces[current];
            if (current != primary || !metrics.Measure(part, Size, out float width))
            {
                GlyphRun shaped = metrics.Shape(part, Size);
                if (shaped.Glyphs.Length == 0 || shaped.Glyphs.Any(g => g.Id == 0))
                {
                    Rune.DecodeFromUtf16(part, out Rune first, out _);
                    Missing(first.Value);
                }

                width = shaped.Width + (current == PrintFace.Social ? Size * 0.28f : 0);
            }

            runs.Add(new Run(current, part, width, level));
            start = end;
        }
    }

    private PrintFace Choose(ReadOnlySpan<char> part)
    {
        Rune.DecodeFromUtf16(part, out Rune first, out _);
        int code = first.Value;
        if (code is < 32 or 0xFFFD or 0x200D or 0xFE0E or 0xFE0F)
        {
            Missing(code);
            return primary;
        }

        if (part.Length == 1 && ContactIcons.IsIcon(part[0]) && faces[PrintFace.Social].Covers(part))
        {
            return PrintFace.Social;
        }

        if (code is >= 0x900 and <= 0x97F && faces[PrintFace.Devanagari].Covers(part))
        {
            return PrintFace.Devanagari;
        }

        if ((code >= 0x1F000 || part.Contains('\uFE0F')) && faces[PrintFace.Emoji].Covers(part))
        {
            return PrintFace.Emoji;
        }

        if (faces[primary].Measure(part, Size, out _))
        {
            return primary;
        }

        if (code >= 0x2E80 && faces[PrintFace.EastAsian].Covers(part))
        {
            return PrintFace.EastAsian;
        }

        if (faces[PrintFace.Extended].Covers(part))
        {
            return PrintFace.Extended;
        }

        if (faces[PrintFace.Emoji].Covers(part))
        {
            return PrintFace.Emoji;
        }

        Missing(code);
        return primary;
    }

    private void Missing(int code) =>
        Problem ??= $"The PDF fonts can't show U+{code:X4}. Edit that character before exporting.";

    private sealed record Run(PrintFace Face, string Text, float Width, sbyte Level);
}
