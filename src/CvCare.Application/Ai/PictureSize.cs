using System.Buffers.Binary;

namespace CvCare.Application.Ai;

/// <summary>Reads how many pixels a picture has from its header, without decoding it.</summary>
internal static class PictureSize
{
    /// <summary>Null when the file stops before it says, or says that it has none.</summary>
    public static (int Width, int Height)? Of(string mediaType, ReadOnlySpan<byte> file)
    {
        (int Width, int Height)? size = mediaType switch
        {
            "image/png" when file.Length >= 24 =>
                (BinaryPrimitives.ReadInt32BigEndian(file[16..]), BinaryPrimitives.ReadInt32BigEndian(file[20..])),
            "image/gif" when file.Length >= 10 =>
                (BinaryPrimitives.ReadUInt16LittleEndian(file[6..]), BinaryPrimitives.ReadUInt16LittleEndian(file[8..])),
            "image/webp" when file.Length >= 30 => OfWebP(file),
            "image/jpeg" => OfJpeg(file),
            _ => null,
        };
        return size is ( > 0, > 0) ? size : null;
    }

    private static (int Width, int Height)? OfWebP(ReadOnlySpan<byte> file) => file[12..16] switch
    {
        [.., (byte)'X'] => (1 + Three(file[24..]), 1 + Three(file[27..])),
        [.., (byte)'L'] when BinaryPrimitives.ReadUInt32LittleEndian(file[21..]) is var bits =>
            (1 + (int)(bits & 0x3FFF), 1 + (int)((bits >> 14) & 0x3FFF)),
        [.., (byte)' '] => (BinaryPrimitives.ReadUInt16LittleEndian(file[26..]) & 0x3FFF,
            BinaryPrimitives.ReadUInt16LittleEndian(file[28..]) & 0x3FFF),
        _ => null,
    };

    // A JPEG is a row of parts, each with its length. The one that starts the picture has its size.
    private static (int Width, int Height)? OfJpeg(ReadOnlySpan<byte> file)
    {
        int at = 2;
        while (at + 9 <= file.Length && file[at] == 0xFF)
        {
            byte kind = file[at + 1];
            if (kind is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                return (BinaryPrimitives.ReadUInt16BigEndian(file[(at + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(file[(at + 5)..]));
            }

            // One may be padded with more of the byte that begins it.
            at += kind == 0xFF ? 1 : 2 + BinaryPrimitives.ReadUInt16BigEndian(file[(at + 2)..]);
        }

        return null;
    }

    private static int Three(ReadOnlySpan<byte> bytes) => bytes[0] | (bytes[1] << 8) | (bytes[2] << 16);
}
