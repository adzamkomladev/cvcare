using CvCare.Application.Export;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Paper;

/// <summary>Measure unhinted advances in font units, independent of the display's DPI. The PDF embeds these bytes.</summary>
internal sealed class FaceSet(string folder)
{
    private readonly Lazy<Metrics>[] _faces =
        [.. Enum.GetValues<PrintFace>().Select(face => new Lazy<Metrics>(() =>
            Load(Path.Combine(folder, face.FileName))))];

    private static Metrics Load(string path)
    {
        try
        {
            return new Metrics(File.ReadAllBytes(path));
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new StorageException("Couldn't open a CV font. Please reinstall CV Care.", problem);
        }
    }

    public Metrics this[PrintFace face] => _faces[(int)face].Value;
    public PrintFont Font(PrintFace face, float size) => new(this, face, size);
}
