using CvCare.Application.Ai;
using CvCare.Application.Import;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Tailoring;

/// <summary>An advert that is only to be had as screenshots: picked, pasted or dropped, and read by the provider.</summary>
public sealed partial class TailorPage
{
    private static readonly FileFilter[] PictureFiles = [new("Pictures", "png;jpg;jpeg;webp;gif")];
    private readonly List<(Picture Picture, string Name)> _pending = [];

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
            switch (Picture.From(bytes))
            {
                case Picture picture:
                    _pending.Clear();
                    _pending.Add((picture, "Clipboard image"));
                    break;
                case PictureProblem problem:
                    _linkError = problem.Message;
                    break;
            }
        }
    }

    private async void ReadPictures(string[] paths)
    {
        using CancellationTokenSource fetch = new();
        _fetch = fetch;
        _linkError = null;
        _pending.Clear();
        try
        {
            List<(Picture, string)> pictures = [];
            if (paths.Length > AdvertPictures.Most)
            {
                _linkError = "Choose up to eight screenshots.";
                return;
            }

            int remaining = AdvertPictures.MaxBytes;
            foreach (string path in paths)
            {
                switch (await services.Pictures.ReadAsync(path, fetch.Token))
                {
                    case Picture picture:
                        remaining -= picture.Data.Length;
                        if (remaining < 0)
                        {
                            _linkError = "Choose screenshots totalling up to 30 MB.";
                            return;
                        }

                        pictures.Add((picture, Path.GetFileName(path)));
                        break;
                    case PictureProblem problem:
                        _linkError = problem.Message;
                        return;
                }
            }

            fetch.Token.ThrowIfCancellationRequested();
            _pending.AddRange(pictures);
        }
        catch (OperationCanceledException) when (fetch.IsCancellationRequested)
        {
            // No pictures have been sent.
        }
        finally
        {
            _fetch = null;
        }
    }

    private void PictureReview()
    {
        if (_pending.Count == 0)
        {
            return;
        }

        Connection connection = _ai.Connection;
        string destination = connection.Custom ? connection.Endpoint : connection.Provider.ToString();
        Text($"Review screenshots for {destination}").Bold().Wrap();
        Text("The entire image will be sent. Remove any pictures containing private details.").Small().Muted().Wrap();
        foreach (var (index, item) in _pending.Index())
        {
            using (Row(id: index).Gap(8).ItemsCenter())
            {
                Text($"{item.Name} · {item.Picture.Data.Length:N0} bytes").Small().Wrap().Grow();
                Button("Remove", RemovePictureCommand(index), ButtonKind.Link);
            }
        }

        Button("Send screenshots", SendPicturesCommand).Disabled(_ai.Offline || !connection.Valid || Fetching);
    }

    [Command]
    private void RemovePicture(int index) => _pending.RemoveAt(index);

    [Command]
    private void SendPictures()
    {
        if (_pending.Count == 0 || !CanReadPictures())
        {
            return;
        }

        Picture[] pictures = [.. _pending.Select(item => item.Picture)];
        _pending.Clear();
        Connection connection = _ai.Connection;
        Retrieve(token => AdvertPictures.ReadAsync(pictures, services.Providers.Connect(connection), token));
    }
}
