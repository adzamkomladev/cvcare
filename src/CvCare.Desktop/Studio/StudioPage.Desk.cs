using CvCare.Desktop.Look;

namespace CvCare.Desktop.Studio;

/// <summary>The two halves of the studio: what is edited, and the page as it will print.</summary>
public sealed partial class StudioPage
{
    private const float SheetWidth = 760;

    private void Editor(bool compact)
    {
        using (Column(id: "editor").Share(43).Border(new Edges(End: compact ? 0 : 1), Colors.Border))
        {
            using (Row(id: "bar").PadX(12).PadTop(4).ItemsCenter().BorderBottom(1, Colors.Border))
            {
                using (Tabs(label: "Editor").Grow())
                {
                    Tab("Content", !_design, DesignCommand(false), id: 0);
                    Tab("Design", _design, DesignCommand(true), id: 1);
                }

                if (compact)
                {
                    Button("Preview", PreviewCommand);
                }
            }

            using (TabPanel(id: _design ? 1 : 0, label: "Editor").Grow().Gap(16).Pad(20).ScrollY().Scrollbars())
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
            using (Row(id: "pages").Gap(8).ItemsCenter().PadX(20).PadY(8).Fill(Colors.Background).BorderBottom(1, Colors.Border))
            {
                if (compact)
                {
                    Button("Edit", PreviewCommand);
                }

                Text($"{_form.Style.Size} · page {_page + 1} of {_pages}").Small().Muted().Grow();
                Button(Icons.Back, PageCommand(-1), ButtonKind.Ghost, label: "Previous page").Disabled(_page == 0);
                Button(Icons.Forward, PageCommand(1), ButtonKind.Ghost, label: "Next page").Disabled(_page + 1 >= _pages);
            }

            if (_image is not null)
            {
                using (Column(id: "sheet").Grow().Pad(24).ItemsCenter().ScrollY().Scrollbars())
                {
                    Image(_image, label: "Print preview").Fit(ImageFit.Contain).FillWidth().MaxWidth(SheetWidth)
                        .Border(1, Colors.Border).Shadow(Colors.App<Shades>().PaperShadow);
                }
            }
        }
    }
}
