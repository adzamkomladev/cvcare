using CvCare.Application.Ai;
using CvCare.Application.Import;
using CvCare.Application.Ports;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Tailoring;

/// <summary>An advert that is only to be had as screenshots: picked, pasted or dropped, and read by the provider.</summary>
public sealed partial class TailorPage
{
    private static readonly FileFilter[] PictureFiles = [new("Pictures", "png;jpg;jpeg;webp;gif")];

    private void PictureButton() =>
        Button(Symbols.Image, "Add screenshots", PickPicturesCommand, ButtonKind.Ghost).Disabled(Fetching)
            .Tooltip(_ai.Offline ? "An AI provider reads the advert in them. Choose one first."
                : "Your AI provider reads the advert in them. You can also paste or drop them here.");

    private bool CanReadPictures()
    {
        if (Fetching)
        {
            return false;
        }

        if (_ai is { Offline: false, Connection.Valid: true })
        {
            return true;
        }

        toasts.Show("Choose an AI provider to read screenshots with.", NoticeKind.Warning);
        return false;
    }

    [Command]
    private async void PickPictures()
    {
        if (!CanReadPictures())
        {
            return;
        }

        FileDialogResult answer = await ShowFileDialog(new FileDialog
        {
            Kind = FileDialogKind.Open,
            AllowMany = true,
            Filters = PictureFiles,
            Title = "Screenshots of the advert",
        });
        if (answer.Paths is { Length: > 0 } paths)
        {
            ReadPictures([.. paths]);
        }
    }

    [Command]
    private void DropPictures()
    {
        if (_open is null && Drag.Files is { Count: > 0 } paths && CanReadPictures())
        {
            ReadPictures([.. paths]);
        }
    }

    // The field sends this only when there are no words on the clipboard to paste.
    [Command]
    private void PastePicture()
    {
        if (ClipboardImage() is { } bytes && CanReadPictures())
        {
            Retrieve(token => Picture.From(bytes) switch
            {
                Picture picture => AdvertPictures.ReadAsync([picture], services.Providers.Connect(_ai.Connection), token),
                PictureProblem problem => Task.FromResult<ReadResult>(new ReadFailure(problem.Message)),
            });
        }
    }

    private void ReadPictures(string[] paths)
    {
        Connection connection = _ai.Connection;
        Retrieve(async token =>
        {
            List<Picture> pictures = [];
            foreach (string path in paths.Take(AdvertPictures.Most + 1))
            {
                switch (await services.Pictures.ReadAsync(path, token))
                {
                    case Picture picture:
                        pictures.Add(picture);
                        break;
                    case PictureProblem problem:
                        return new ReadFailure(problem.Message);
                }
            }

            return await AdvertPictures.ReadAsync(pictures, services.Providers.Connect(connection), token);
        });
    }
}
