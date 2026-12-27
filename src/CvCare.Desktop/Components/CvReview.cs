using CvCare.Desktop.Look;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Components;

/// <summary>A CV beside what it stands on: how it answers the job, where each line came from, and what was kept
/// out of it.</summary>
public sealed partial class CvReview : View
{
    private const float Stacked = 1080;

    private readonly CvPaper _paper = new();
    private Pane _pane = Pane.Match;

    private enum Pane
    {
        Match,
        Sources,
        KeptOut,
    }

    public TailoredCv? Cv { get; private set; }

    /// <summary>Shows another CV, from its first pane.</summary>
    public void Show(TailoredCv cv)
    {
        (Cv, _paper.Cv) = (cv, cv);
        _pane = Pane.Match;
    }

    protected override void Render()
    {
        if (Cv is not { } cv)
        {
            return;
        }

        // Side by side each half scrolls by itself. One over the other, they scroll as one.
        bool stacked = Below(Stacked);
        ScrollMode half = stacked ? ScrollMode.None : ScrollMode.Vertical;
        using (Row(id: "review").Grow().Direction(stacked ? Axis.Column : Axis.Row)
            .Scroll(stacked ? ScrollMode.Vertical : ScrollMode.None))
        {
            using (Column(id: "evidence").Share(stacked ? 0 : 43).FillWidth(stacked)
                .Border(stacked ? default : new Edges(End: 1), Colors.Border))
            {
                Panes(cv);
                using (TabPanel(id: (int)_pane, label: "Evidence").Share(!stacked).Gap(16).Pad(20).Scroll(half).Scrollbars())
                {
                    Open(cv);
                }
            }

            using (Column(id: "desk").Share(stacked ? 0 : 57).FillWidth(stacked).Pad(24)
                .Fill(Colors.App<Shades>().Quiet).Scroll(half).Scrollbars())
            {
                Place(_paper);
            }
        }
    }

    private void Panes(TailoredCv cv)
    {
        using (Tabs(label: "Evidence").PadX(12).PadTop(4).BorderBottom(1, Colors.Border))
        {
            Tab("Match", _pane is Pane.Match, ShowPaneCommand(Pane.Match), id: (int)Pane.Match);
            Tab("Sources", _pane is Pane.Sources, ShowPaneCommand(Pane.Sources), id: (int)Pane.Sources);
            Tab("Kept out", _pane is Pane.KeptOut, ShowPaneCommand(Pane.KeptOut), count: cv.Rejected.Count, id: (int)Pane.KeptOut);
        }
    }

    [Command]
    private void ShowPane(Pane pane) => _pane = pane;
}
