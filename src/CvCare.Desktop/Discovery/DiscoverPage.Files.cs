using CvCare.Application.Discovery;
using CvCare.Application.Import;
using CvCare.Application.Ports;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private string? _fileName;
    private string _fileFocus = "";

    [Command]
    private void DropCv()
    {
        if (_screen == Screen.Search && !Busy && Drag.Files is [var path])
        {
            ReadCv(path);
        }
    }

    [Command]
    private async void BrowseCv()
    {
        FileDialogResult answer = await ShowFileDialog(new FileDialog { Kind = FileDialogKind.Open });
        if (!Busy && answer.Path is { } path)
        {
            ReadCv(path);
        }
    }

    private async void ReadCv(string path)
    {
        using CancellationTokenSource work = new();
        _work = work;
        _problem = null;
        try
        {
            var result = await services.Imports.ReadAsync(path, work.Token);
            work.Token.ThrowIfCancellationRequested();
            switch (result)
            {
                case SourceText text:
                    string focus = SearchFocus.From(Prefill.Read(text.Text));
                    UseFile(Path.GetFileName(path), focus);
                    if (focus.Length == 0)
                    {
                        _problem = "No roles or skills recognised. Add a career focus before searching.";
                    }

                    break;
                case ReadFailure failure:
                    _problem = failure.Message;
                    break;
            }
        }
        catch (OperationCanceledException) when (work.IsCancellationRequested)
        {
            // The window closed before the file finished reading.
        }
        finally
        {
            _work = null;
        }
    }

    private void UseFile(string label, string focus)
    {
        _fileName = label;
        _fileFocus = focus;
        _selected = null;
        _edited = false;
        _applications = null;
        RefreshSources();
        _source.Selected = FileIndex;
        _focus.Value = focus;
    }
}
