using CvCare.Application.Ports;

namespace CvCare.Desktop.Look;

/// <summary>The brand's colours: burgundy to act on, coral for small touches, and a warm, quiet page around the CV.
/// The values are those of the brand kit in <c>docs/brand</c>.</summary>
internal static class Palette
{
    private static readonly ColorF Coral = ColorF.FromRgb(0xFF6058);
    private static readonly ColorF LightInk = ColorF.FromRgb(0x271A20);
    private static readonly ColorF DarkInk = ColorF.FromRgb(0xFFF8F0);

    private static readonly Theme Day = Shape(Light());
    private static readonly Theme Night = Shape(Dark());

    public static Theme For(Appearance appearance) => appearance switch
    {
        Appearance.Light => Day,
        Appearance.Dark => Night,
        _ => Theme.Follow(Day, Night),
    };

    private static Theme Light() => Theme.Light with
    {
        Background = ColorF.FromRgb(0xFAF7F5),
        Surface = ColorF.FromRgb(0xFFFFFF),
        RaisedSurface = ColorF.FromRgb(0xFFFFFF),
        Field = ColorF.FromRgb(0xFFFFFF),
        Border = ColorF.FromRgb(0xE4DBDC),
        FieldBorder = ColorF.FromRgb(0x918087),
        Text = LightInk,
        MutedText = ColorF.FromRgb(0x65585F),
        Accent = ColorF.FromRgb(0x751333),
        OnAccent = ColorF.FromRgb(0xFFFFFF),
        FocusRing = ColorF.FromRgb(0xAC2D51),
        Selection = ColorF.FromRgb(0xFFE1DC),
        Success = ColorF.FromRgb(0x176447),
        Warning = ColorF.FromRgb(0x834700),
        Error = ColorF.FromRgb(0xAA1C31),
        Hover = LightInk.WithAlpha(0.05f),
        Pressed = LightInk.WithAlpha(0.10f),
        Well = ColorF.FromRgb(0xF5EFED),
        Track = ColorF.FromRgb(0xD8CCCE),
        Tooltip = LightInk,
        TooltipText = DarkInk,
        CardShadow = new BoxShadow(0, 1, 2, LightInk.WithAlpha(0.04f)),
        PopupShadow = new BoxShadow(0, 12, 32, LightInk.WithAlpha(0.16f)),
        AppColors = new Shades(
            Quiet: ColorF.FromRgb(0xF5EFED),
            AccentSoft: ColorF.FromRgb(0xFFE9E5),
            Rail: ColorF.FromRgb(0xF6F1EF),
            PaperShadow: new BoxShadow(0, 4, 22, LightInk.WithAlpha(0.10f))),
    };

    private static Theme Dark() => Theme.Dark with
    {
        Background = ColorF.FromRgb(0x191619),
        Surface = ColorF.FromRgb(0x231F22),
        RaisedSurface = ColorF.FromRgb(0x2E282C),
        Field = ColorF.FromRgb(0x231F22),
        Border = ColorF.FromRgb(0x423A3E),
        FieldBorder = ColorF.FromRgb(0x93838A),
        Text = DarkInk,
        MutedText = ColorF.FromRgb(0xC7B9C0),
        Accent = Coral,
        OnAccent = ColorF.FromRgb(0x2B1019),
        FocusRing = ColorF.FromRgb(0xFFA899),
        Selection = ColorF.FromRgb(0x49202B),
        Success = ColorF.FromRgb(0x80DCB2),
        Warning = ColorF.FromRgb(0xFFCA77),
        Error = ColorF.FromRgb(0xFFA2AB),
        Hover = DarkInk.WithAlpha(0.06f),
        Pressed = DarkInk.WithAlpha(0.12f),
        Well = ColorF.FromRgb(0x2E282C),
        Track = ColorF.FromRgb(0x5A4E54),
        Tooltip = DarkInk,
        TooltipText = LightInk,
        AppColors = new Shades(
            Quiet: ColorF.FromRgb(0x191619),
            AccentSoft: ColorF.FromRgb(0x43232C),
            Rail: ColorF.FromRgb(0x151215),
            PaperShadow: new BoxShadow(0, 4, 22, ColorF.FromRgb(0x000000).WithAlpha(0.40f))),
    };

    // What light and dark share, so that nothing moves as one turns into the other.
    private static Theme Shape(Theme theme) => theme with
    {
        Radius = 8,
        CardRadius = 14,
        CaptionSize = 12,
        HeadingSize = 20,
        TitleSize = 28,
        KeyCaps = true,
    };
}

/// <summary>The app's own colours beside the theme's.</summary>
/// <param name="Quiet">The desk that everything lies on.</param>
/// <param name="AccentSoft">Behind what is picked: the open page, the open tab, the value of a setting.</param>
/// <param name="Rail">The side of the window that the sections are listed on.</param>
/// <param name="PaperShadow">Under a sheet of paper.</param>
internal sealed record Shades(ColorF Quiet, ColorF AccentSoft, ColorF Rail, BoxShadow PaperShadow);
