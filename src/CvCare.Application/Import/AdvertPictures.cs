using CvCare.Application.Ai;
using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Application.Tailoring.Stages;

namespace CvCare.Application.Import;

/// <summary>Copies a job advert out of screenshots. Code can't tell whether a picture was read right, so the text is
/// only ever an advert for the user to read over, and never a fact about them.</summary>
public static class AdvertPictures
{
    public const int Most = 8;

    // All of them go in one request, which every provider limits in size.
    private const int MaxBytes = 30_000_000;

    public static async Task<ReadResult> ReadAsync(
        IReadOnlyList<Picture> pictures, ILanguageModel model, CancellationToken cancellation)
    {
        if (pictures.Count > Most || pictures.Sum(picture => (long)picture.Data.Length) > MaxBytes)
        {
            return new ReadFailure($"Add up to {Most} screenshots at a time, 30 MB in all.");
        }

        PromptInput input = new PromptInput().Section("pictures", $"{pictures.Count}, in reading order");
        StageRunner runner = new(model, new TailoringOptions());
        return await runner.RunAsync(Stage.ReadPictures, input, cancellation, pictures) switch
        {
            StageOutput<PicturesAnswer>(var answer) when string.Join('\n', answer.Lines).Trim() is { Length: > 0 } text => new SourceText(text),
            StageOutput<PicturesAnswer> => new ReadFailure("No text was found in that. Try a sharper picture."),
            AiFailure failure => new ReadFailure(failure.Message),
        };
    }
}
