using CvCare.Application.Export;
using CvCare.Desktop.Look;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Components;

/// <summary>Render through the PDF typesetter. While it works, keep only the latest pending selection.</summary>
internal sealed partial class PrintPreview(IPaper paper) : View, IDisposable
{
    private CvDocument? _document;
    private ImageSource? _image;
    private int _page;
    private int _pages;
    private bool _drawing;
    private bool _pending;

    public void Show(CvDocument document)
    {
        _document = document;
        _page = _pages = 0;
        Request();
    }

    public void Dispose()
    {
        _pending = false;
        _document = null;
        _image?.Dispose();
        _image = null;
    }

    private async void Request()
    {
        _image?.Dispose();
        _image = null;
        _pending = true;
        if (_drawing)
        {
            return;
        }

        _drawing = true;
        try
        {
            while (_pending && _document is { } document)
            {
                _pending = false;
                int page = _page;
                PaperPreview preview = await Task.Run(() => paper.Preview(document, page));
                if (!_pending && _document is not null)
                {
                    _pages = preview.Pages;
                    _image = ImageSource.FromEncoded(preview.Png);
                }
            }
        }
        finally
        {
            _drawing = false;
        }
    }

    protected override void Render()
    {
        using (Column(id: "print", role: Role.Article, label: "Your CV").FillWidth().Gap(12).ItemsCenter())
        {
            if (_pages > 1)
            {
                using (Row().ItemsCenter().Gap(10))
                {
                    Button(Icons.Back, PageCommand(-1), ButtonKind.Ghost, label: "Previous page").Disabled(_page == 0);
                    Text($"Page {_page + 1} of {_pages}").Small().Muted();
                    Button(Icons.Forward, PageCommand(1), ButtonKind.Ghost, label: "Next page")
                        .Disabled(_page + 1 >= _pages);
                }
            }

            if (_image is null)
            {
                Spinner(label: "Preparing print preview");
            }
            else
            {
                Image(_image, label: "Print preview").Fit(ImageFit.Contain).FillWidth().MaxWidth(740)
                    .Shadow(Colors.App<Shades>().PaperShadow);
            }
        }
    }

    [Command]
    private void Page(int change)
    {
        _page = Math.Clamp(_page + change, 0, _pages - 1);
        Request();
    }
}
