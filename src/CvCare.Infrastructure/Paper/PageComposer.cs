using System.Globalization;
using CvCare.Application.Export;
using CvCare.Domain.Tailoring;

namespace CvCare.Infrastructure.Paper;

/// <summary>Turns set lines into what is drawn: the colours of the style, its rules and bars, and where each word goes.</summary>
internal static class PageComposer
{
    private const uint White = 0xFFFFFF;
    private const uint Body = 0x1A242B;
    private const uint Faded = 0x414E5A;
    private const uint Side = 0xF2F5F7;

    public static PrintPlan Compose(Typesetter setter, PaperStyle style) => new(
        setter.Width, setter.Height, [.. Enumerable.Range(0, setter.Count).Select(page => Page(setter, style, page))])
        { ExportProblem = setter.ExportProblem };

    private static PrintPage Page(Typesetter setter, PaperStyle style, int number)
    {
        uint accent = uint.Parse(style.Accent.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        float header = number == 0 ? setter.HeaderBottom : 0;
        bool banner = style.Header == HeaderStyle.Banner && header > 0;
        List<PrintBlock> blocks = [];
        if (banner)
        {
            blocks.Add(new PrintBlock(0, 0, setter.Width, header, accent));
        }
        else if (style.Header == HeaderStyle.Rule && header > 0)
        {
            blocks.Add(new PrintBlock(39, header, setter.Width - 78, 1.6f, accent));
        }

        if (setter.SideWidth > 0)
        {
            float width = setter.SideWidth + 25;
            blocks.Add(new PrintBlock(style.Columns == Columns.Left ? 0 : setter.Width - width, header, width,
                setter.Height - header, Side));
        }

        List<PrintText> texts = [];
        foreach (PrintLine line in setter.Page(number))
        {
            if (line.Kind == Ink.Heading && style.Headings == HeadingStyle.Rule && line.Last)
            {
                blocks.Add(new PrintBlock(line.X, line.Y + 4, line.Width, 0.7f, accent));
            }
            else if (line.Kind == Ink.Heading && style.Headings == HeadingStyle.Bar)
            {
                blocks.Add(new PrintBlock(line.X, line.Y - line.Font.Size, 3, line.Font.Size + 2, accent));
            }

            Words(texts, line, line.Kind switch
            {
                Ink.Name or Ink.Contact or Ink.Headline when banner && line.Y < header => White,
                Ink.Name or Ink.Heading => accent,
                Ink.Contact or Ink.Detail => Faded,
                _ => Body,
            });
        }

        return new PrintPage(blocks, texts);
    }

    private static void Words(List<PrintText> texts, PrintLine line, uint color)
    {
        float wide = line.Font.MeasureText(line.Text);
        float extra = line.Width - line.Indent - wide;
        float x = line.X + line.Indent;
        if (line.Prefix.Length > 0)
        {
            float mark = line.Alignment switch { Alignment.Center => extra / 2, Alignment.Right => extra, _ => 0 };
            Add(line.Prefix, line.X + mark, line.Font.MeasureText(line.Prefix), Alignment.Left);
        }

        // Distributing words from the left reverses RTL phrases. Keep the whole bidi line together.
        if (line.Alignment == Alignment.Justify && !line.Last && line.Text.Contains(' ')
            && !line.Text.AsSpan().ContainsAnyInRange('\u0590', '\u08FF'))
        {
            string[] words = line.Text.Split(' ');
            float gap = line.Font.MeasureText(" ") + (extra / (words.Length - 1));
            foreach (string word in words)
            {
                float width = line.Font.MeasureText(word);
                Add(word, x, width, Alignment.Left);
                x += width + gap;
            }

            return;
        }

        switch (line.Alignment)
        {
            case Alignment.Center:
                Add(line.Text, x + (extra / 2), wide, Alignment.Center);
                break;
            case Alignment.Right:
                Add(line.Text, x + extra, wide, Alignment.Right);
                break;
            default:
                Add(line.Text, x, wide, Alignment.Left);
                break;
        }

        void Add(string text, float left, float width, Alignment anchor) =>
            line.Font.Place(texts, new PrintText(text, line.Face, line.Font.Size, left, line.Y, width, anchor, color));
    }
}
