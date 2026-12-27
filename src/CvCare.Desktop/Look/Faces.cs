namespace CvCare.Desktop.Look;

/// <summary>The brand's two typefaces, shipped beside the app: Inter to read, Manrope for headings.</summary>
internal static class Faces
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts");

    /// <summary>The faces of the interface, one variable file at two weights.</summary>
    public static UiFontFiles Interface { get; } = new()
    {
        Regular = Path.Combine(Folder, "Inter.ttf"),
        Bold = Path.Combine(Folder, "Inter.ttf"),
        Weight = 400,
        BoldWeight = 600,
    };

    /// <summary>The face of a heading. It is the interface's bold until <see cref="Add"/> has been called.</summary>
    public static FontId Heading { get; private set; } = FontId.Bold;

    /// <summary>Adds what the interface's faces leave out. Called once, as the app starts.</summary>
    public static void Add(FontLibrary fonts) => Heading = fonts.Add(Path.Combine(Folder, "Manrope-Bold.ttf"));

    extension(Element<Command> text)
    {
        /// <summary>Set as the name of a page.</summary>
        public Element<Command> AsTitle() => text.Title().Font(Heading).LineHeight(36f / 28).Wrap();

        /// <summary>Set as the name of a card or a part of a page.</summary>
        public Element<Command> AsHeading() => text.Heading().Font(Heading).LineHeight(28f / 20).Wrap();
    }
}
