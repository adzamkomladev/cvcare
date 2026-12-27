using CvCare.Application.Export;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Studio;

/// <summary>The two halves of the studio: what is edited, and the page as it will print.</summary>
public sealed partial class StudioPage
{
    private const float SheetWidth = 760;
    private bool _drawing;
    private bool _pending;

    // Only one render at a time. Take an immutable snapshot and discard it if the user has moved on.
    private async void RequestPreview()
    {
        _pending = true;
        if (_drawing)
        {
            return;
        }

        _drawing = true;
        try
        {
            while (_pending)
            {
                _pending = false;
                int revision = _revision;
                int page = _page;
                CvDocument document = _form.Read();
                PaperPreview result = await Task.Run(() => services.Paper.Preview(document, page));
                if (revision == _revision)
                {
                    Draw(result);
                }
            }
        }
        finally
        {
            _drawing = false;
        }
    }

    private void Draw(PaperPreview preview)
    {
        _pages = preview.Pages;
        _page = Math.Min(_page, _pages - 1);
        _image?.Dispose();
        _image = ImageSource.FromEncoded(preview.Png);
    }

    private void Editor(bool compact)
    {
        using (Column(id: "editor").Share(43).Clip())
        {
            using (Bar())
            {
                using (CurrentUi.TabStrip("Editor").Grow())
                {
                    Tab("Content", !_design, DesignCommand(false), id: 0);
                    Tab("Design", _design, DesignCommand(true), id: 1);
                }

                if (compact)
                {
                    Button("Preview", PreviewCommand);
                }
            }

            using (TabPanel(id: _design ? 1 : 0, label: "Editor").Grow().Gap(28).PadX(compact ? 20 : 36).PadTop(12).PadBottom(32)
                .ScrollY().Scrollbars().Morph("editor").Transition(Moves.Part(_design)))
            {
                if (_design)
                {
                    Templates();
                }
                else
                {
                    Entries();
                }
            }
        }
    }

    private void Desk(bool compact)
    {
        using (Column(id: "desk").Share(57).Fill(Colors.App<Shades>().Quiet))
        {
            using (Row(id: "pages").Gap(4).ItemsCenter().PadX(24).PadTop(12).MinHeight(44))
            {
                if (_pages == 0)
                {
                    Text("Preparing preview…").Small().Muted().Grow();
                }
                else
                {
                    Text($"{_form.Style.Size} · page {_page + 1} of {_pages}").Small().Muted().Grow();
                }

                if (_pages > 1)
                {
                    Button(Icons.Back, PageCommand(-1), ButtonKind.Ghost, label: "Previous page").Disabled(_page == 0);
                    Button(Icons.Forward, PageCommand(1), ButtonKind.Ghost, label: "Next page").Disabled(_page + 1 >= _pages);
                }

                if (compact)
                {
                    Button("Edit", PreviewCommand);
                }
            }

            if (_image is not null)
            {
                using (Column(id: "sheet").Grow().PadX(24).PadTop(8).PadBottom(24).ItemsCenter().ScrollY().Scrollbars())
                {
                    Image(_image, label: "Print preview").Fit(ImageFit.Contain).FillWidth().MaxWidth(SheetWidth)
                        .Shadow(Colors.App<Shades>().PaperShadow);
                }
            }
        }
    }
}
