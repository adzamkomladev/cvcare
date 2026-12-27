using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Tailoring;
using SkiaSharp;

namespace CvCare.Infrastructure.Paper;

public sealed class Paper : IPaper
{
    public PaperPreview Preview(CvDocument document, int page)
    {
        using Typesetter plan = new(document.Style);
        plan.Layout(document);
        using SKSurface surface = SKSurface.Create(new SKImageInfo((int)plan.Width * 2, (int)plan.Height * 2));
        surface.Canvas.Scale(2);
        Draw(surface.Canvas, plan, document.Style, Math.Clamp(page, 0, plan.Count - 1));
        using SKImage image = surface.Snapshot();
        using SKData png = image.Encode(SKEncodedImageFormat.Png, 95);
        return new PaperPreview(plan.Count, png.ToArray());
    }

    public Task ExportAsync(CvDocument document, string path, CancellationToken cancellation) =>
        Task.Run(() => Write(document, path, cancellation), cancellation);

    private static void Write(CvDocument document, string path, CancellationToken cancellation)
    {
        string draft = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using Typesetter plan = new(document.Style);
            plan.Layout(document);
            using (FileStream file = File.Create(draft))
            using (SKDocument pdf = SKDocument.CreatePdf(file))
            {
                for (int page = 0; page < plan.Count; page++)
                {
                    cancellation.ThrowIfCancellationRequested();
                    SKCanvas canvas = pdf.BeginPage(plan.Width, plan.Height);
                    Draw(canvas, plan, document.Style, page);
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

    private static void Draw(SKCanvas canvas, Typesetter plan, PaperStyle style, int page)
    {
        canvas.Clear(SKColors.White);
        SKColor accent = SKColor.Parse(style.Accent);
        using SKPaint paint = new() { IsAntialias = true, Color = accent };
        float header = page == 0 ? plan.HeaderBottom : 0;
        bool banner = style.Header == HeaderStyle.Banner && header > 0;
        if (banner)
        {
            canvas.DrawRect(0, 0, plan.Width, header, paint);
        }
        else if (style.Header == HeaderStyle.Rule && header > 0)
        {
            canvas.DrawRect(39, header, plan.Width - 78, 1.6f, paint);
        }

        if (plan.SideWidth > 0)
        {
            float width = plan.SideWidth + 25;
            paint.Color = new SKColor(242, 245, 247);
            canvas.DrawRect(style.Columns == Columns.Left ? 0 : plan.Width - width, header, width,
                plan.Height - header, paint);
        }

        foreach (PrintLine line in plan.Page(page))
        {
            paint.Color = line.Kind switch
            {
                Ink.Name or Ink.Contact or Ink.Headline when banner && line.Y < header => SKColors.White,
                Ink.Name or Ink.Heading => accent,
                Ink.Contact or Ink.Detail => new SKColor(65, 78, 90),
                _ => new SKColor(26, 36, 43),
            };
            if (line.Kind == Ink.Heading && style.Headings == HeadingStyle.Rule && line.Last)
            {
                canvas.DrawRect(line.X, line.Y + 4, line.Width, 0.7f, paint);
            }
            else if (line.Kind == Ink.Heading && style.Headings == HeadingStyle.Bar)
            {
                canvas.DrawRect(line.X, line.Y - line.Font.Size, 3, line.Font.Size + 2, paint);
            }

            DrawText(canvas, line, paint);
        }
    }

    private static void DrawText(SKCanvas canvas, PrintLine line, SKPaint paint)
    {
        float extra = line.Width - line.Indent - line.Font.MeasureText(line.Text);
        float x = line.X + line.Indent + (line.Alignment switch
        {
            Alignment.Center => extra / 2,
            Alignment.Right => extra,
            _ => 0,
        });
        if (line.Prefix.Length > 0)
        {
            canvas.DrawText(line.Prefix, x - line.Indent, line.Y, SKTextAlign.Left, line.Font, paint);
        }

        if (line.Alignment == Alignment.Justify && !line.Last && line.Text.Contains(' '))
        {
            string[] words = line.Text.Split(' ');
            float gap = line.Font.MeasureText(" ") + extra / (words.Length - 1);
            foreach (string word in words)
            {
                canvas.DrawText(word, x, line.Y, SKTextAlign.Left, line.Font, paint);
                x += line.Font.MeasureText(word) + gap;
            }
        }
        else
        {
            canvas.DrawText(line.Text, x, line.Y, SKTextAlign.Left, line.Font, paint);
        }
    }
}
