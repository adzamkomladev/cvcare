using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Tailoring;
using SkiaSharp;

namespace CvCare.Infrastructure.Paper;

/// <summary>Sets a CV on pages, and writes those pages as a PDF whose text can be selected and searched.</summary>
public sealed class Paper : IPaper
{
    private readonly FaceSet _faces = new(Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts"));

    public PrintPlan Plan(CvDocument document)
    {
        using Typesetter setter = new(document.Style, _faces);
        setter.Layout(document);
        return PageComposer.Compose(setter, document.Style);
    }

    public Task ExportAsync(CvDocument document, string path, CancellationToken cancellation) =>
        Task.Run(() => Write(document, path, cancellation), cancellation);

    private void Write(CvDocument document, string path, CancellationToken cancellation)
    {
        string draft = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            PrintPlan plan = Plan(document);
            using (FileStream file = File.Create(draft))
            using (SKDocument pdf = SKDocument.CreatePdf(file))
            {
                foreach (PrintPage page in plan.Pages)
                {
                    cancellation.ThrowIfCancellationRequested();
                    Draw(pdf.BeginPage(plan.Width, plan.Height), page);
                    pdf.EndPage();
                }

                pdf.Close();
            }

            File.Move(draft, path, true);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new StorageException("Couldn't export the PDF. Choose a writable folder and try again.", problem);
        }
        finally
        {
            try
            {
                File.Delete(draft);
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                // Don't obscure the original save failure.
            }
        }
    }

    private void Draw(SKCanvas canvas, PrintPage page)
    {
        using SKPaint paint = new() { IsAntialias = true };
        foreach (PrintBlock block in page.Blocks)
        {
            paint.Color = Opaque(block.Color);
            canvas.DrawRect(block.X, block.Y, block.Width, block.Height, paint);
        }

        Dictionary<(PrintFace, float), SKFont> fonts = [];
        foreach (PrintText text in page.Texts)
        {
            if (!fonts.TryGetValue((text.Face, text.Size), out SKFont? font))
            {
                font = _faces.Font(text.Face, text.Size);
                fonts.Add((text.Face, text.Size), font);
            }

            paint.Color = Opaque(text.Color);
            canvas.DrawText(text.Text, text.X, text.Baseline, SKTextAlign.Left, font, paint);
        }

        foreach (SKFont font in fonts.Values)
        {
            font.Dispose();
        }
    }

    private static SKColor Opaque(uint color) => new(color | 0xFF000000);
}
