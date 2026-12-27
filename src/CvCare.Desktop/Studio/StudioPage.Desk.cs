using CvCare.Desktop.Components;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Studio;

/// <summary>The two halves of the studio: what is edited, and the page as it will print.</summary>
public sealed partial class StudioPage
{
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
                .ScrollY().Morph("editor").Transition(Moves.Part(_design)))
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
                Text(_preview.Summary).Small().Muted().Grow();
                if (compact)
                {
                    Button("Edit", PreviewCommand);
                }
            }

            using (Column(id: "sheet").Grow().PadX(24).PadTop(8).PadBottom(24).ScrollY())
            {
                Place(_preview);
            }
        }
    }
}
