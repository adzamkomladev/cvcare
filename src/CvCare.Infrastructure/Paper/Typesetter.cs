using System.Globalization;
using System.Text;
using CvCare.Application.Export;
using CvCare.Domain.Tailoring;
using SkiaSharp;

namespace CvCare.Infrastructure.Paper;

/// <summary>All measurements and baselines are PDF points. Both outputs consume this page plan.</summary>
internal sealed class Typesetter(PaperStyle style) : IDisposable
{
    private const float Margin = 39;
    private readonly PaperStyle _style = style;
    private readonly Dictionary<Ink, SKFont> _fonts = [];
    private readonly Dictionary<string, SKTypeface> _faces = [];
    private readonly List<List<PrintLine>> _pages = [[]];
    private int _page;
    private float _y = Margin;

    public float Width { get; } = style.Size == PaperSize.A4 ? 595 : 612;
    public float Height { get; } = style.Size == PaperSize.A4 ? 842 : 792;
    public int Count => _pages.Count;
    public float HeaderBottom { get; private set; }
    public float SideWidth { get; private set; }

    public void Layout(CvDocument document)
    {
        foreach (Paragraph p in document.Header.Where(line => line.Printed))
        {
            Add(p, Margin, Width - 2 * Margin);
        }

        HeaderBottom = _page == 0 ? _y + 14 : 0;
        _y += 20;
        int firstPage = _page;
        float start = _y;
        Paragraph[] side = [.. Editions.Body(document, true)];
        SideWidth = side.Length == 0 ? 0 : 183;
        float left = _style.Columns == Columns.Left ? SideWidth : 0;
        foreach (Paragraph p in Editions.Body(document, false))
        {
            Add(p, Margin + left, Width - 2 * Margin - SideWidth);
        }

        _page = firstPage;
        _y = start;
        foreach (Paragraph p in side)
        {
            Add(p, left == 0 ? Width - Margin - SideWidth + 28 : Margin, SideWidth - 28);
        }
    }

    public IReadOnlyList<PrintLine> Page(int number) => _pages[number];

    private void Add(Paragraph paragraph, float x, float width)
    {
        Ink kind = paragraph.Kind;
        SKFont font = Font(kind);
        float advance = font.Size * 1.28f;
        float space = _style.Spacing;
        _y += kind switch { Ink.Heading => space * 2.8f, Ink.Title => space * 1.6f, Ink.Detail => 1, _ => space };
        string text = kind == Ink.Heading && _style.Headings == HeadingStyle.Capitals
            ? paragraph.Text.ToUpperInvariant() : paragraph.Text;
        string prefix = kind == Ink.Bullet ? _style.Marker switch
        {
            Marker.Dot => "•",
            Marker.Square => "▪",
            Marker.Dash => "–",
            _ => "",
        } : "";
        float indent = prefix.Length > 0 ? 13 : kind == Ink.Heading && _style.Headings == HeadingStyle.Bar ? 9 : 0;
        bool header = kind is Ink.Name or Ink.Headline or Ink.Contact;
        Alignment alignment = header && _style.Header == HeaderStyle.Center ? Alignment.Center :
            kind is Ink.Bullet or Ink.Body ? _style.Alignment : Alignment.Left;
        string[] lines = [.. Wrap(text, font, width - indent)];
        for (int i = 0; i < lines.Length; i++)
        {
            float keep = i == 0 && kind is Ink.Heading or Ink.Title ? advance * 2 : 0;
            if (_y + advance + keep > Height - Margin)
            {
                if (++_page == _pages.Count)
                {
                    _pages.Add([]);
                }

                _y = Margin;
            }

            _pages[_page].Add(new PrintLine(lines[i], font, kind, x, _y + font.Size, width, indent,
                i == 0 ? prefix : "", alignment, i == lines.Length - 1));
            _y += advance;
        }

        if (kind == Ink.Heading && _style.Headings == HeadingStyle.Rule)
        {
            _y += 4;
        }
    }

    private SKFont Font(Ink kind)
    {
        if (_fonts.TryGetValue(kind, out SKFont? font))
        {
            return font;
        }

        bool bold = kind is Ink.Name or Ink.Title or Ink.Heading;
        bool serif = _style.Typeface == Typeface.Serif || (_style.Typeface == Typeface.Paired && bold);
        string resource = $"fonts/Liberation{(serif ? "Serif" : "Sans")}-{(bold ? "Bold" : "Regular")}.ttf";
        if (!_faces.TryGetValue(resource, out SKTypeface? face))
        {
            using Stream stream = typeof(Typesetter).Assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidOperationException("A bundled font is missing.");
            using SKData data = SKData.Create(stream);
            face = SKTypeface.FromData(data);
            _faces.Add(resource, face);
        }

        int delta = kind switch
        {
            Ink.Name => 17,
            Ink.Headline => 3,
            Ink.Heading => 3,
            Ink.Title => 1,
            Ink.Detail or Ink.Contact => -1,
            _ => 0
        };
        font = new SKFont(face, _style.Points + delta);
        _fonts.Add(kind, font);
        return font;
    }

    private static IEnumerable<string> Wrap(string text, SKFont font, float width)
    {
        foreach (string paragraph in text.ReplaceLineEndings("\n").Split('\n'))
        {
            StringBuilder line = new();
            foreach (string word in paragraph.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length > 0 && font.MeasureText($"{line} {word}") > width)
                {
                    yield return line.ToString();
                    line.Clear();
                }

                if (line.Length > 0)
                {
                    line.Append(' ');
                }

                if (font.MeasureText(word) > width)
                {
                    TextElementEnumerator pieces = StringInfo.GetTextElementEnumerator(word);
                    while (pieces.MoveNext())
                    {
                        string piece = pieces.GetTextElement();
                        if (line.Length > 0 && font.MeasureText($"{line}{piece}") > width)
                        {
                            yield return line.ToString();
                            line.Clear();
                        }

                        line.Append(piece);
                    }
                }
                else
                {
                    line.Append(word);
                }
            }

            if (line.Length > 0)
            {
                yield return line.ToString();
            }
        }
    }

    public void Dispose()
    {
        foreach (SKFont font in _fonts.Values)
        {
            font.Dispose();
        }

        foreach (SKTypeface face in _faces.Values)
        {
            face.Dispose();
        }
    }
}

internal sealed record PrintLine(string Text, SKFont Font, Ink Kind, float X, float Y, float Width, float Indent,
    string Prefix, Alignment Alignment, bool Last);
