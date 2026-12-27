using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Infrastructure.Pdf;

namespace CvCare.Infrastructure.Paper;

/// <summary>Translate the shared layout's point coordinates into PDF's bottom-left system.</summary>
internal sealed class PdfWriter(nint document, FaceSet faces)
{
    private readonly Dictionary<PrintFace, MappedFont> _mapped = [];

    public static void Write(PrintPlan plan, FaceSet faces, FileStream output, CancellationToken cancellation)
    {
        lock (PdfLibrary.Gate)
        {
            cancellation.ThrowIfCancellationRequested();
            PdfLibrary.Init();
            nint document = PdfEditing.Create();
            PdfWriter writer = new(document, faces);
            try
            {
                Check(document != 0);
                writer.Prepare(plan, cancellation);
                for (int i = 0; i < plan.Pages.Count; i++)
                {
                    cancellation.ThrowIfCancellationRequested();
                    writer.Page(plan, i, cancellation);
                }

                cancellation.ThrowIfCancellationRequested();
                PdfSink.Save(document, output);
            }
            finally
            {
                foreach (MappedFont font in writer._mapped.Values)
                {
                    if (font.Handle != 0)
                    {
                        PdfEditing.CloseFont(font.Handle);
                    }
                }

                if (document != 0)
                {
                    PdfLibrary.Close(document);
                }

                PdfLibrary.Destroy();
            }
        }
    }

    private void Prepare(PrintPlan plan, CancellationToken cancellation)
    {
        foreach (PrintText text in plan.Pages.SelectMany(p => p.Texts))
        {
            cancellation.ThrowIfCancellationRequested();
            if (!_mapped.TryGetValue(text.Face, out MappedFont? font))
            {
                font = new MappedFont(faces[text.Face]);
                _mapped.Add(text.Face, font);
            }

            font.Include(text);
        }

        foreach (MappedFont font in _mapped.Values)
        {
            cancellation.ThrowIfCancellationRequested();
            Check(font.Load(document));
        }
    }

    private void Page(PrintPlan plan, int index, CancellationToken cancellation)
    {
        nint page = PdfEditing.Page(document, index, plan.Width, plan.Height);
        Check(page != 0);
        try
        {
            foreach (PrintBlock b in plan.Pages[index].Blocks)
            {
                nint obj = PdfEditing.Rectangle(b.X, plan.Height - b.Y - b.Height, b.Width, b.Height);
                Check(obj != 0);
                Insert(page, obj, b.Color, PdfEditing.SetMode(obj, 2, 0) != 0);
            }

            foreach (PrintText text in plan.Pages[index].Texts)
            {
                cancellation.ThrowIfCancellationRequested();
                AddText(page, text, plan.Height);
            }

            Check(PdfEditing.Generate(page) != 0);
        }
        finally
        {
            PdfLibrary.ClosePage(page);
        }
    }

    private unsafe void AddText(nint page, PrintText text, float height)
    {
        MappedFont mapped = _mapped[text.Face];
        if (text.Face.NeedsShaping)
        {
            nint mark = 0;
            foreach (var piece in mapped.Pieces(text))
            {
                nint part = PdfEditing.Text(document, mapped.Handle, text.Size);
                Check(part != 0);
                Insert(page, part, text.Color, piece.Set(part, text.X, height - text.Baseline)
                    && mapped.Mark(document, part, text, ref mark));
            }

            return;
        }

        int count = text.Text.Length - 1;
        Span<float> offsets = count < 1 ? [] : count < 256 ? stackalloc float[count] : new float[count];
        Check(faces[text.Face].Measure(text.Text, text.Size, out _, offsets));

        nint obj = PdfEditing.Text(document, mapped.Handle, text.Size);
        Check(obj != 0);
        float* matrix = stackalloc float[] { 1, 0, 0, 1, text.X, height - text.Baseline };
        fixed (float* p = offsets)
        {
            Insert(page, obj, text.Color, mapped.SetPlain(obj, text.Text)
                && (count < 1 || PdfEditing.SetPositions(obj, p, (nuint)count) != 0)
                && PdfEditing.SetMatrix(obj, matrix) != 0);
        }
    }

    private static void Insert(nint page, nint obj, uint color, bool ready)
    {
        if (!ready || PdfEditing.SetColor(obj, color >> 16, (color >> 8) & 255, color & 255, 255) == 0)
        {
            PdfEditing.Destroy(obj);
            throw new StorageException("Couldn't place part of the CV on the page.");
        }

        Check(PdfEditing.Insert(page, obj) != 0);
    }

    private static void Check(bool success)
    {
        if (!success)
        {
            throw new StorageException("PDFium couldn't create this PDF. The existing file is unchanged.");
        }
    }
}
