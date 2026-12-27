using CvCare.Application.Export;
using CvCare.Desktop.Look;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Components;

/// <summary>A CV beside what it stands on: how it answers the job, where each line came from, and what was kept
/// out of it.</summary>
public sealed partial class CvReview(IPaper paper, Action? browse = null) : View, IDisposable
{
    private const float Stacked = 1080;

    private readonly CvPaper _paper = new();
    private readonly PrintPreview _preview = new(paper);
    private bool _text;
    public Template Layout { get; private set; } = null!;
    private Pane _pane = Pane.Match;
    private bool _onwards;
    private bool _fresh;

    private enum Pane
    {
        Match,
        Sources,
        KeptOut,
    }

    public TailoredCv? Cv { get; private set; }

    /// <summary>Shows another CV, from its first pane.</summary>
    public void Show(TailoredCv cv, Template layout)
    {
        (Cv, _paper.Cv) = (cv, cv);
        SetLayout(layout);
        (_pane, _fresh) = (Pane.Match, true);
    }

    public void SetLayout(Template layout)
    {
        Layout = layout;
        _text = false;
        _preview.Show(Editions.Create(Cv!, layout));
    }

    public void Dispose() => _preview.Dispose();

    protected override void Render()
    {
        if (Cv is not { } cv)
        {
            return;
        }

        // Side by side each half scrolls by itself. One over the other, they scroll as one.
        bool stacked = Below(Stacked);
        float side = SectionPage.SideOf(Below(SectionPage.Stacked));
        ScrollMode half = stacked ? ScrollMode.None : ScrollMode.Vertical;
        using (Row(id: "review").Grow().Direction(stacked ? Axis.Column : Axis.Row)
            .Scroll(stacked ? ScrollMode.Vertical : ScrollMode.None))
        {
            using (Column(id: "evidence").Share(stacked ? 0 : 43).FillWidth(stacked).Clip())
            {
                using (Row().PadX(side).PadBottom(8))
                using (CurrentUi.TabStrip("Evidence"))
                {
                    Tab("Match", _pane is Pane.Match, ShowPaneCommand(Pane.Match), id: (int)Pane.Match);
                    Tab("Sources", _pane is Pane.Sources, ShowPaneCommand(Pane.Sources), id: (int)Pane.Sources);
                    Tab("Kept out", _pane is Pane.KeptOut, ShowPaneCommand(Pane.KeptOut), count: cv.Rejected.Count, id: (int)Pane.KeptOut);
                }

                using (TabPanel(id: (int)_pane, label: "Evidence").Share(!stacked).Gap(24).PadX(side).PadTop(16).PadBottom(32)
                    .Scroll(half).Scrollbars().Morph("pane").Transition(Moves.Part(_onwards)))
                {
                    Open(cv);
                }
            }

            using (Column(id: "desk").Share(stacked ? 0 : 57).FillWidth(stacked).Pad(20).Gap(10)
                .Fill(Colors.App<Shades>().Quiet).Scroll(half).Scrollbars())
            {
                using (Row().Gap(8).ItemsCenter())
                {
                    Text(_text ? "Checked wording" : Format($"{Layout.Name} · {Layout.Style.Size}")).Small().Muted()
                        .Grow().Ellipsis();
                    if (browse is not null)
                    {
                        Button("Change template", BrowseCommand, ButtonKind.Link);
                    }

                    Button(_text ? "Print layout" : "Read text", ToggleTextCommand, ButtonKind.Link);
                }

                Place(_text ? (View)_paper : _preview);
            }
        }
    }

    [Command]
    private void ToggleText() => _text = !_text;

    [Command]
    private void Browse() => browse?.Invoke();

    [Command]
    private void ShowPane(Pane pane)
    {
        _onwards = pane > _pane;
        _pane = pane;
    }

    [Command]
    private void Settled() => _fresh = false;
}
