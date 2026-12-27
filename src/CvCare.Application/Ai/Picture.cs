namespace CvCare.Application.Ai;

/// <summary>A picture for a model to read, in one of the kinds that every provider takes.</summary>
public sealed record Picture
{
    /// <summary>Providers take 10 MB once it is written as text, which makes it a third longer.</summary>
    public const int MaxBytes = 7_000_000;

    private const int MaxSide = 8000;

    private Picture(string mediaType, ReadOnlyMemory<byte> data) => (MediaType, Data) = (mediaType, data);

    public string MediaType { get; }

    public ReadOnlyMemory<byte> Data { get; }

    public string DataUri => $"data:{MediaType};base64,{Convert.ToBase64String(Data.Span)}";

    /// <summary>The picture in these bytes, or why it can't be used. Goes by what is in the file, not its name.</summary>
    public static PictureResult From(ReadOnlyMemory<byte> data)
    {
        if (data.Length > MaxBytes)
        {
            return new PictureProblem("Choose pictures under 7 MB each.");
        }

        ReadOnlySpan<byte> bytes = data.Span;
        string? type = bytes switch
        {
            [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, ..] => "image/png",
            [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
            [(byte)'G', (byte)'I', (byte)'F', (byte)'8', ..] => "image/gif",
            [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _, (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..] => "image/webp",
            _ => null,
        };
        if (type is null)
        {
            return new PictureProblem("Choose PNG, JPEG, WebP or GIF pictures.");
        }

        // A screenshot of a whole page can be taller than any provider takes.
        return PictureSize.Of(type, bytes) switch
        {
            null => new PictureProblem("That picture is damaged. Take it again or choose another."),
            ( > MaxSide, _) or (_, > MaxSide) =>
                new PictureProblem("That picture is over 8,000 pixels long. Take it in two or more parts."),
            _ => new Picture(type, data),
        };
    }
}

public union PictureResult(Picture, PictureProblem);

public sealed record PictureProblem(string Message);
