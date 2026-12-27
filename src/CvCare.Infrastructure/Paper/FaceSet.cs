using CvCare.Application.Export;
using SkiaSharp;

namespace CvCare.Infrastructure.Paper;

/// <summary>The four typefaces a CV is printed in. They ship beside the app, where the window reads them too, and
/// each is opened once, when something is first set in it.</summary>
internal sealed class FaceSet(string folder)
{
    private readonly Lazy<SKTypeface>[] _faces =
        [.. Enum.GetValues<PrintFace>().Select(face => new Lazy<SKTypeface>(() => Open(folder, face)))];

    // Unhinted and unrounded: a PDF has no pixels to round to, and the screen draws at any size.
    public SKFont Font(PrintFace face, float size) => new(_faces[(int)face].Value, size)
    {
        Hinting = SKFontHinting.None,
        LinearMetrics = true,
        Subpixel = true,
    };

    private static SKTypeface Open(string folder, PrintFace face) =>
        SKTypeface.FromFile(Path.Combine(folder, face.FileName))
        ?? SKTypeface.FromFamilyName(null, face.IsBold ? SKFontStyle.Bold : SKFontStyle.Normal);
}
