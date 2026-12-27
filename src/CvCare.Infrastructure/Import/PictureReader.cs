using CvCare.Application.Ai;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Import;

public sealed class PictureReader : IPictureReader
{
    public async Task<PictureResult> ReadAsync(string path, CancellationToken cancellation)
    {
        try
        {
            return new FileInfo(path).Length > Picture.MaxBytes
                ? new PictureProblem("Choose pictures under 7 MB each.")
                : Picture.From(await File.ReadAllBytesAsync(path, cancellation));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return new PictureProblem("Couldn't open that picture.");
        }
    }
}
