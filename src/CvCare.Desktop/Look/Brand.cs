using System.Globalization;

namespace CvCare.Desktop.Look;

/// <summary>The brand's pictures, built into the app.</summary>
internal static class Brand
{
    /// <summary>The name as it is written for people. In code it is one word.</summary>
    public const string Name = "CV Care";
    public const string Version = "v" + BuildInfo.Version;
#if DEBUG
    public const string Build = "Debug";
#else
    public const string Build = "Release";
#endif

    /// <summary>How wide the logo is for its height.</summary>
    public const float LogoShape = 885f / 192;

    public static string Initials(string name)
    {
        string[] words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 0 ? "" : (StringInfo.GetNextTextElement(words[0])
            + (words.Length > 1 ? StringInfo.GetNextTextElement(words[^1]) : "")).ToUpperInvariant();
    }

    private static readonly ImageSource OnLight = ImageSource.FromEncoded(Read("cv-care-wordmark.svg"));
    private static readonly ImageSource OnDark = ImageSource.FromEncoded(Read("cv-care-wordmark-dark.svg"));

    public static ImageSource Logo(bool dark) => dark ? OnDark : OnLight;

    /// <summary>The folded page with its heart, on its own.</summary>
    public static ImageSource Mark { get; } = ImageSource.FromEncoded(Icon());

    /// <summary>The window's icon.</summary>
    public static byte[] Icon() => Read("cv-care-app.svg");

    private static byte[] Read(string name)
    {
        using Stream picture = typeof(Brand).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"{name} isn't built into the app.");
        using MemoryStream bytes = new();
        picture.CopyTo(bytes);
        return bytes.ToArray();
    }
}
