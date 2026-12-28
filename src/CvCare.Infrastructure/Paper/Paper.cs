using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Tailoring;

namespace CvCare.Infrastructure.Paper;

/// <summary>Sets a CV on pages, and writes those pages as a PDF whose text can be selected and searched.</summary>
public sealed class Paper : IPaper
{
    private readonly FaceSet _faces = new(Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts"));

    public PrintPlan Plan(CvDocument document)
    {
        Typesetter setter = new(document.Style, _faces);
        setter.Layout(document);
        return PageComposer.Compose(setter, document.Style);
    }

    public Task ExportAsync(CvDocument document, string path, CancellationToken cancellation) =>
        Task.Run(() => Write(Plan(document), path, cancellation), cancellation);

    public Task WriteAsync(PrintPlan plan, string path, CancellationToken cancellation) =>
        Task.Run(() => Write(plan, path, cancellation), cancellation);

    private void Write(PrintPlan plan, string path, CancellationToken cancellation)
    {
        string draft = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            if (plan.ExportProblem is { } warning)
            {
                throw new StorageException(warning);
            }

            FileStreamOptions options = new() { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            using (FileStream file = new(draft, options))
            {
                PdfWriter.Write(plan, _faces, file, cancellation);
            }

            cancellation.ThrowIfCancellationRequested();
            File.Move(draft, path, true);
        }
        catch (Exception problem) when (problem is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            throw new StorageException("PDF export is unavailable. Please reinstall CV Care.", problem);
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
}
