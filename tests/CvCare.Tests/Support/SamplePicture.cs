using System.Buffers.Binary;
using CvCare.Application.Ai;

namespace CvCare.Tests.Support;

/// <summary>The start of a PNG file: enough to be taken for one, and nothing to look at.</summary>
internal static class SamplePicture
{
    public static byte[] Header(int width = 100, int height = 50)
    {
        byte[] file = [0x89, .. "PNG"u8, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, .. "IHDR"u8, .. new byte[8]];
        BinaryPrimitives.WriteInt32BigEndian(file.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(file.AsSpan(20), height);
        return file;
    }

    public static Picture Png() => Picture.From(Header()) switch
    {
        Picture picture => picture,
        PictureProblem problem => throw new InvalidOperationException(problem.Message),
    };
}
