using CvCare.Application.Discovery;
using CvCare.Application.Import;
using CvCare.Application.Ports;
using CvCare.Domain.Evidence;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private string? _fileName;
    private string _fileFocus = "";
    private sealed record LocalCv(string Name, HashSet<string> Terms, string[] Lines);
    private LocalCv? _chosenFile;
    private LocalCv? _lastFile;

    [Command]
    private void DropCv()
    {
        if (!Busy && Drag.Files is [var path] && (_screen is Screen.Search or Screen.Results or Screen.Saved or Screen.Inbox))
        {
            ReadCv(path, compare: _comparing is not null, rank: _screen != Screen.Search && _comparing is null);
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

    private async void ReadCv(string path, bool compare = false, bool rank = false)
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
                    var profile = Prefill.Read(text.Text);
                    var book = FactBook.From(profile);
                    var terms = JobComparison.ProfileTerms(book);
                    string[] lines = [.. JobComparison.ProfileLines(book)];
                    if (rank)
                    {
                        RankFile(new LocalCv(Path.GetFileName(path), terms, lines));
                        break;
                    }

                    if (compare)
                    {
                        _files[Path.GetFileName(path)] = terms;
                        _comparisonFor = null;
                        break;
                    }

                    string focus = SearchFocus.From(profile);
                    UseFile(Path.GetFileName(path), focus);
                    _chosenFile = new LocalCv(Path.GetFileName(path), terms, lines);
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
        _chosenFile = null;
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
