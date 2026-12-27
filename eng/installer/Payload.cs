// Shared by the Unix packagers and the tests that inspect all packages, including the MSI.
internal static class Payload
{
    public static readonly string[] Fonts =
    [
        "Inter.ttf", "Inter-OFL.txt", "Manrope-Bold.ttf", "Manrope-OFL.txt",
        "LiberationSans-Regular.ttf", "LiberationSans-Bold.ttf", "LiberationSerif-Regular.ttf",
        "LiberationSerif-Bold.ttf", "DejaVuSans.ttf", "DroidSansFallback.ttf", "NotoEmoji.ttf",
        "NotoSansDevanagari-Regular.ttf", "fa-brands-400.ttf"
    ];

    public static readonly string[] Notices =
    [
        "Apache-2.txt", "CushtyUI.txt", "CushtyUI-notices.md", "Dotnet.txt", "Dotnet-notices.txt",
        "Extensions.txt", "Liberation.txt", "MPL-1.1.txt", "Pdfium-Binaries.txt", "PDFium.txt",
        "DejaVu-LICENSE.txt", "Droid-LICENSE.txt", "Noto-LICENSE.txt", "NotoEmoji-LICENSE.txt", "FontAwesome-LICENSE.txt"
    ];
}
