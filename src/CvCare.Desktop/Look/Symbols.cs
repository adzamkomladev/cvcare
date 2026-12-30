namespace CvCare.Desktop.Look;

/// <summary>The app's own icons, drawn with a thin round pen on a 24 px square, as the stock ones are.</summary>
internal static class Symbols
{
    public static VectorPath Pencil { get; } = Draw(path => path
        .Path("M14 6l4 4M4 16L17 3a1.5 1.5 0 0 1 2 0l2 2a1.5 1.5 0 0 1 0 2L8 20l-5 1z"));
    public static VectorPath Mail { get; } = Draw(path => path.Path("M3 5h18v14H3zM3 6l9 7 9-7"));
    public static VectorPath Pin { get; } = Draw(path => path.Circle(12, 10, 2.5f)
        .Path("M12 22s7.5-7.5 7.5-12a7.5 7.5 0 0 0-15 0C4.5 14.5 12 22 12 22z"));
    public static VectorPath Key { get; } = Draw(path => path.Circle(16, 8, 5)
        .Path("M12.5 11.5L3 21M5 19l-2-2M8 16l-2-2").Circle(17.5f, 6.5f, 0.7f));

    public static VectorPath Monitor { get; } = Draw(path => path
        .Path("M4 4h16a1.5 1.5 0 0 1 1.5 1.5v10A1.5 1.5 0 0 1 20 17H4a1.5 1.5 0 0 1-1.5-1.5v-10A1.5 1.5 0 0 1 4 4zM12 17v4M8 21h8"));

    public static VectorPath Cloud { get; } = Draw(path => path
        .Path("M7 18.5a4.5 4.5 0 1 1-.8-8.9A6.2 6.2 0 0 1 18.3 11a3.8 3.8 0 1 1 0 7.5H7z"));

    public static VectorPath Chat { get; } = Draw(path => path
        .Path("M4.6 16A9 8 0 1 1 9 19l-5.5 2zM8 9h8M8 13h5"));

    public static VectorPath Templates { get; } = Draw(path => path
        .Path("M3 3h7v8H3zM14 3h7v5h-7zM3 15h7v6H3zM14 12h7v9h-7z"));

    public static VectorPath Person { get; } = Draw(path => path.Circle(12, 8, 4).Path("M4 21a8 8 0 0 1 16 0"));

    public static VectorPath Bookmark { get; } = Draw(path => path
        .Path("M5.5 5A1.5 1.5 0 0 1 7 3.5h10A1.5 1.5 0 0 1 18.5 5v16L12 16.5 5.5 21z"));

    public static VectorPath Briefcase { get; } = Draw(path => path
        .Path("M4 7.5h16a1.5 1.5 0 0 1 1.5 1.5v10a1.5 1.5 0 0 1-1.5 1.5H4A1.5 1.5 0 0 1 2.5 19V9A1.5 1.5 0 0 1 4 7.5z")
        .Path("M8.5 7.5V5A1.5 1.5 0 0 1 10 3.5h4A1.5 1.5 0 0 1 15.5 5v2.5M2.5 13h19"));

    public static VectorPath Sparkle { get; } = Draw(path => path
        .Path("M11 4l1.8 5.2L18 11l-5.2 1.8L11 18l-1.8-5.2L4 11l5.2-1.8z")
        .Path("M19 15.5v5M16.5 18h5"));

    public static VectorPath Sliders { get; } = Draw(path => path
        .Path("M4 7h8M18 7h2M4 17h2M12 17h8")
        .Circle(15, 7, 2.5f)
        .Circle(9, 17, 2.5f));

    public static VectorPath Sheet { get; } = Draw(path => path
        .Path("M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8zM14 3v5h5")
        .Path("M9 13h6M9 17h4"));

    /// <summary>A sheet with a tick on it: the app's mark.</summary>
    public static VectorPath CheckedSheet { get; } = Draw(path => path
        .Path("M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8zM14 3v5h5")
        .Path("M9 14.5l2.2 2.2 4-4.2"));

    public static VectorPath Shield { get; } = Draw(path => path
        .Path("M12 21.5s7.5-3.6 7.5-9.5V5.5L12 2.8 4.5 5.5V12c0 5.9 7.5 9.5 7.5 9.5z")
        .Path("M9 11.8l2.1 2.1 3.9-4"));

    public static VectorPath Bin { get; } = Draw(path => path
        .Path("M4 6.5h16M9 6.5V4h6v2.5M6 6.5l.9 13A1.5 1.5 0 0 0 8.4 21h7.2a1.5 1.5 0 0 0 1.5-1.5l.9-13")
        .Path("M10 11v5.5M14 11v5.5"));

    /// <summary>An arrow into a tray: something brought in.</summary>
    public static VectorPath Import { get; } = Draw(path => path
        .Path("M12 3.5v11M7.5 10.5L12 15l4.5-4.5")
        .Path("M4 16v3a1.5 1.5 0 0 0 1.5 1.5h13A1.5 1.5 0 0 0 20 19v-3"));

    public static VectorPath Up { get; } = Draw(path => path.Path("M12 19V5.5M6.5 11L12 5.5l5.5 5.5"));

    public static VectorPath Down { get; } = Draw(path => path.Path("M12 5v13.5M6.5 13l5.5 5.5 5.5-5.5"));

    public static VectorPath Eye { get; } = Draw(path => path
        .Path("M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12z").Circle(12, 12, 2.75f));

    public static VectorPath EyeOff { get; } = Draw(path => path
        .Path("M5.5 7.3C3.5 9.200 2.5 12 2.5 12S6 18.5 12 18.5c1.700 0 3.200-.5 4.500-1.200M9.500 5.800c.8-.2 1.600-.3 2.500-.3 6 0 9.500 6.500 9.500 6.500s-.8 1.600-2.300 3.200M4 4l16 16"));

    public static VectorPath Image { get; } = Draw(path => path
        .Path("M5 4h14a1.500 1.500 0 0 1 1.500 1.500v13A1.500 1.500 0 0 1 19 20H5a1.500 1.500 0 0 1-1.500-1.500v-13A1.500 1.500 0 0 1 5 4zM4 17l5-5 4 4 2.500-2.500L20 18").Circle(15, 9, 1.5f));

    public static VectorPath Sun { get; } = Draw(path => path
        .Circle(12, 12, 4.25f)
        .Path("M12 1.5v2.75M12 19.75v2.75M1.5 12h2.75M19.75 12h2.75")
        .Path("M4.6 4.6l1.9 1.9M17.5 17.5l1.9 1.9M4.6 19.4l1.9-1.9M17.5 6.5l1.9-1.9"));

    public static VectorPath Moon { get; } = Draw(path => path.Path("M20.5 12.8A8.6 8.6 0 1 1 11.2 3.5a6.7 6.7 0 0 0 9.3 9.3z"));

    public static VectorPath Folder { get; } = Draw(path => path
        .Path("M3 6.5A1.5 1.5 0 0 1 4.5 5h4.6l2.2 2.5h8.2A1.5 1.5 0 0 1 21 9v9a1.5 1.5 0 0 1-1.5 1.5h-15A1.5 1.5 0 0 1 3 18z"));

    private static VectorPath Draw(Func<PathBuilder, PathBuilder> shape) =>
        shape(new PathBuilder()).Build().WithStroke(1.75f, LineCap.Round, LineJoin.Round);
}
