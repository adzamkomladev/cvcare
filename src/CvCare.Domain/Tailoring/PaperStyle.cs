using System.Globalization;

namespace CvCare.Domain.Tailoring;

public enum Columns { Full, Left, Right }
public enum Typeface { Sans, Serif, Paired }
public enum PaperSize { A4, Letter }
public enum HeaderStyle { Classic, Center, Rule, Banner }
public enum HeadingStyle { Rule, Plain, Capitals, Bar }
public enum Alignment { Left, Center, Right, Justify }
public enum Marker { Dot, Dash, Square, None }
public enum SkillLayout { Inline, List, Separated }

public sealed record PaperStyle
{
    public Columns Columns { get; init; }
    public Typeface Typeface { get; init; } = Typeface.Paired;
    public PaperSize Size { get; init; }
    public HeaderStyle Header { get; init; } = HeaderStyle.Rule;
    public HeadingStyle Headings { get; init; }
    public Alignment Alignment { get; init; }
    public Marker Marker { get; init; }
    public SkillLayout Skills { get; init; }
    public bool SocialIcons { get; init; }
    public string Accent { get; init; } = "#204C63";
    public int Points { get; init; } = 11;
    public int Spacing { get; init; } = 5;

    public static PaperStyle Classic { get; } = new();
    public static PaperStyle Modern { get; } = new()
    {
        Columns = Columns.Left,
        Typeface = Typeface.Sans,
        Header = HeaderStyle.Banner,
        Headings = HeadingStyle.Capitals,
        Accent = "#175652",
        Skills = SkillLayout.List,
    };

    public bool Valid => Points is >= 9 and <= 14 && Spacing is >= 2 and <= 10 && Readable(Accent)
        && Enum.IsDefined(Columns) && Enum.IsDefined(Typeface) && Enum.IsDefined(Size) && Enum.IsDefined(Header)
        && Enum.IsDefined(Headings) && Enum.IsDefined(Alignment) && Enum.IsDefined(Marker) && Enum.IsDefined(Skills);

    // The accent must work both as text on white and behind white text in a banner.
    public static bool Readable(string color)
    {
        if (color is not { Length: 7 } || color[0] != '#' || !color.Skip(1).All(char.IsAsciiHexDigit))
        {
            return false;
        }

        double Channel(int start)
        {
            double value = byte.Parse(color.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255d;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        double luminance = 0.2126 * Channel(1) + 0.7152 * Channel(3) + 0.0722 * Channel(5);
        return 1.05 / (0.05 + luminance) >= 4.5;
    }
}

public sealed record Template(string Name, PaperStyle Style)
{
    public static IReadOnlyList<string> StandardSidebar { get; } = ["Education", "Skills"];

    public IReadOnlyList<string> Order { get; init; } = [];
    public IReadOnlyList<string> Sidebar { get; init; } = StandardSidebar;

    public bool SameLayout(Template other) => Style == other.Style && Order.SequenceEqual(other.Order)
        && Sidebar.SequenceEqual(other.Sidebar);
}
