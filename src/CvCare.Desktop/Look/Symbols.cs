namespace CvCare.Desktop.Look;

/// <summary>The app's own icons, drawn with a thin round pen on a 24 px square, as the stock ones are.</summary>
internal static class Symbols
{
    public static VectorPath Person { get; } = Draw(path => path.Circle(12, 8, 4).Path("M4 21a8 8 0 0 1 16 0"));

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

    public static VectorPath Key { get; } = Draw(path => path
        .Circle(8, 15.5f, 4.5f)
        .Path("M11.2 12.3L20.5 3M16 7.5l3 3"));

    public static VectorPath Folder { get; } = Draw(path => path
        .Path("M3 6.5A1.5 1.5 0 0 1 4.5 5h4.6l2.2 2.5h8.2A1.5 1.5 0 0 1 21 9v9a1.5 1.5 0 0 1-1.5 1.5h-15A1.5 1.5 0 0 1 3 18z"));

    private static VectorPath Draw(Func<PathBuilder, PathBuilder> shape) =>
        shape(new PathBuilder()).Build().WithStroke(1.75f, LineCap.Round, LineJoin.Round);
}
