using CvCare.Domain.Tailoring;

namespace CvCare.Application.Export;

/// <summary>Where everything on the printed pages goes, in points from the top left. The PDF and the screen both draw
/// this and nothing else, so that what is seen is what prints.</summary>
public sealed record PrintPlan(float Width, float Height, IReadOnlyList<PrintPage> Pages)
{
    public string? ExportProblem { get; init; }
}

/// <summary>One page: the blocks of colour first, then the words over them.</summary>
public sealed record PrintPage(IReadOnlyList<PrintBlock> Blocks, IReadOnlyList<PrintText> Texts);

public readonly record struct PrintBlock(float X, float Y, float Width, float Height, uint Color);

/// <param name="Baseline">What the letters stand on.</param>
/// <param name="Width">How wide the words are as printed.</param>
/// <param name="Anchor">The side that has to be exact where another text engine makes them a hair wider or narrower.</param>
/// <param name="Color">0xRRGGBB.</param>
public readonly record struct PrintText(
    string Text, PrintFace Face, float Size, float X, float Baseline, float Width, Alignment Anchor, uint Color);

public enum PrintFace { Sans, SansBold, Serif, SerifBold, Extended, Emoji, Devanagari, EastAsian, Social }

public static class PrintFaces
{
    extension(PrintFace face)
    {
        public bool IsBold => face is PrintFace.SansBold or PrintFace.SerifBold;
        public bool NeedsShaping => face is not (PrintFace.Sans or PrintFace.SansBold or PrintFace.Serif or PrintFace.SerifBold);

        /// <summary>The file beside the app that holds it. The preview and the PDF have to be set in the same one.</summary>
        public string FileName => face switch
        {
            PrintFace.Sans => "LiberationSans-Regular.ttf",
            PrintFace.SansBold => "LiberationSans-Bold.ttf",
            PrintFace.Serif => "LiberationSerif-Regular.ttf",
            PrintFace.SerifBold => "LiberationSerif-Bold.ttf",
            PrintFace.Extended => "DejaVuSans.ttf",
            PrintFace.Emoji => "NotoEmoji.ttf",
            PrintFace.Devanagari => "NotoSansDevanagari-Regular.ttf",
            PrintFace.EastAsian => "DroidSansFallback.ttf",
            PrintFace.Social => "fa-brands-400.ttf",
            _ => throw new ArgumentOutOfRangeException(nameof(face)),
        };
    }
}

public interface IPaper
{
    /// <summary>Sets the whole document. It only measures, so it is quick, but not free: keep it off the window's thread.</summary>
    PrintPlan Plan(CvDocument document);

    Task WriteAsync(PrintPlan plan, string path, CancellationToken cancellation);
}
