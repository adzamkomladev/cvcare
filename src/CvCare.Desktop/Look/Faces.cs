using CvCare.Application.Export;

namespace CvCare.Desktop.Look;

/// <summary>The brand's two typefaces, shipped beside the app: Inter to read, Manrope for headings.
/// One that is missing or empty is no reason not to start: the system's face takes its place.</summary>
internal static class Faces
{
    private static FontId[] _print = [];

    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts");

    /// <summary>The faces of the interface, one variable file at two weights.</summary>
    public static UiFontFiles Interface { get; } = InterfaceFrom(Folder);

    /// <summary>The face of a heading. It is the interface's bold until <see cref="Add"/> has been called.</summary>
    public static FontId Heading { get; private set; } = FontId.Bold;

    /// <summary>Adds what the interface's faces leave out. Called once, as the app starts.</summary>
    public static void Add(FontLibrary fonts)
    {
        Heading = HeadingFrom(Folder, fonts);
        _print = [.. Enum.GetValues<PrintFace>().Select(face => Shipped(Folder, face.FileName) is { } path ? fonts.Add(path)
            : face.IsBold ? FontId.Bold : FontId.Regular)];
    }

    /// <summary>The face a CV is printed in: the very file the PDF embeds.</summary>
    public static FontId Print(PrintFace face) => _print.Length > (int)face ? _print[(int)face]
        : face.IsBold ? FontId.Bold : FontId.Regular;

    /// <summary>How far the letters' line begins above what they stand on, as a share of their size.</summary>
    public static float Ascent(PrintFace face) => face switch
    {
        PrintFace.Sans or PrintFace.SansBold => 0.905f,
        PrintFace.Serif or PrintFace.SerifBold => 0.891f,
        PrintFace.Devanagari => 0.896f,
        PrintFace.Social => 0.875f,
        _ => 0.928f,
    };

    internal static UiFontFiles InterfaceFrom(string folder) => new()
    {
        Regular = Shipped(folder, "Inter.ttf"),
        Bold = Shipped(folder, "Inter.ttf"),
        Weight = 400,
        BoldWeight = 600,
    };

    internal static FontId HeadingFrom(string folder, FontLibrary fonts) =>
        Shipped(folder, "Manrope-Bold.ttf") is { } path ? fonts.Add(path) : FontId.Bold;

    private static string? Shipped(string folder, string name) =>
        new FileInfo(Path.Combine(folder, name)) is { Exists: true, Length: > 0 } file ? file.FullName : null;

    extension(Element<Command> text)
    {
        /// <summary>Set as the name of a page.</summary>
        public Element<Command> AsTitle() => text.Title().Font(Heading).LineHeight(36f / 28).Wrap();

        /// <summary>Set as the name of a card or a part of a page.</summary>
        public Element<Command> AsHeading() => text.Heading().Font(Heading).LineHeight(28f / 20).Wrap();
    }
}
