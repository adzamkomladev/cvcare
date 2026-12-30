using CvCare.Application.Export;
using CvCare.Desktop.Look;
using CvCare.Desktop.Tailoring;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Components;

/// <summary>A CV beside what it stands on: how it answers the job, where each line came from, what was kept out of it,
/// and once it is saved, the advert and what the user notes. One row of tabs, and the CV always in sight.</summary>
internal sealed partial class CvReview(IPaper paper, Action? browse = null) : View
{
    private const float Stacked = 1080;

    /// <summary>What the tabs of a saved CV take, all of them in sight.</summary>
    private const float TabsWidth = 550;

    private readonly PrintPreview _preview = new(paper);
    private readonly HashSet<string> _unfolded = [];
    private TailorRun? _run;
    private TailorPage? _revising;
    private Pane _pane = Pane.Match;
    private bool _onwards;
    private bool _fresh;
    private bool _options;

    private enum Pane
    {
        Match,
        Sources,
        KeptOut,
        Advert,
        Details,
        Progress,
    }

    public Template Layout { get; private set; } = null!;
    public TailoredCv? Cv { get; private set; }

    /// <summary>Opens a draft of a saved CV, at a requirement or at none.</summary>
    public Action<string?>? Revise { get; set; }

    /// <summary>The advert it was tailored to, and what the user notes about the job, where it has been saved.</summary>
    public View? Advert { get; set; }
    public View? Details { get; set; }
    public View? Tracking { get; set; }

    public void ShowProgress() => ShowPane(Pane.Progress);

    /// <summary>What there is to know about the CV shown, over it.</summary>
    public string? Note { get; set; }

    /// <summary>Shows a saved CV, from its first pane.</summary>
    public void Show(TailoredCv cv, Template layout)
    {
        Cv = cv;
        (_run, _revising, _options) = (null, null, false);
        (_pane, _fresh) = (Pane.Match, true);
        _unfolded.Clear();
        SetLayout(layout);
    }

    /// <summary>Shows a CV that can be tailored again, with what is being added to it unfolded.</summary>
    public void Show(TailoredCv cv, TailorRun run, TailorPage revising)
    {
        Show(cv, run.Template);
        (_run, _revising) = (run, revising);
        _unfolded.UnionWith(run.Drafts.Keys);
    }

    public void SetLayout(Template layout)
    {
        Layout = layout;
        _preview.Show(Editions.Create(Cv!, layout));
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
            Evidence(cv, stacked, half);
            using (Column(id: "desk").Share(stacked ? 0 : 57).FillWidth(stacked).Pad(20).Gap(10)
                .Fill(Colors.App<Shades>().Quiet).Scroll(half))
            {
                using (Row().Gap(8).ItemsCenter())
                {
                    Text($"{Layout.Name} · {_preview.Summary}").Small().Muted().Grow().Ellipsis();
                    if (browse is not null)
                    {
                        Button("Change template", BrowseCommand, ButtonKind.Link);
                    }
                }

                if (Note is { } note)
                {
                    Banner(NoticeKind.Info, note);
                }

                Place(_preview);
            }
        }
    }

    private void Evidence(TailoredCv cv, bool stacked, ScrollMode half)
    {
        float side = SectionPage.SideOf(Below(SectionPage.Stacked));
        using (Column(id: "evidence").Share(stacked ? 0 : 43).FillWidth(stacked)
            .MinWidth(stacked || Details is null ? 0 : TabsWidth).Clip())
        {
            using (Row().PadStart(side).PadBottom(8))
            using (CurrentUi.TabStrip("Evidence", wrap: Details is not null && (Below(610) || CurrentUi.TextScale > 1.15f)))
            {
                Tab("Match", _pane is Pane.Match, ShowPaneCommand(Pane.Match), id: (int)Pane.Match);
                Tab("Sources", _pane is Pane.Sources, ShowPaneCommand(Pane.Sources), id: (int)Pane.Sources);
                Tab("Kept out", _pane is Pane.KeptOut, ShowPaneCommand(Pane.KeptOut), count: cv.Rejected.Count, id: (int)Pane.KeptOut);
                if (Tracking is not null)
                {
                    Tab("Progress", _pane is Pane.Progress, ShowPaneCommand(Pane.Progress), id: (int)Pane.Progress);
                }

                if (Advert is not null)
                {
                    Tab("Advert", _pane is Pane.Advert, ShowPaneCommand(Pane.Advert), id: (int)Pane.Advert);
                }

                if (Details is not null)
                {
                    Tab("Details", _pane is Pane.Details, ShowPaneCommand(Pane.Details), id: (int)Pane.Details);
                }
            }

            using (TabPanel(id: (int)_pane, label: "Evidence").Share(!stacked).Gap(24).PadX(side).PadTop(12).PadBottom(28)
                .Scroll(half).Morph("pane").Transition(Moves.Part(_onwards)))
            {
                switch (_pane)
                {
                    case Pane.Match:
                        Match(cv);
                        break;
                    case Pane.Sources:
                        Sources(cv);
                        break;
                    case Pane.KeptOut:
                        KeptOut(cv);
                        break;
                    case Pane.Progress:
                        Place(Tracking!);
                        break;
                    case Pane.Advert:
                        Place(Advert!);
                        break;
                    default:
                        Place(Details!);
                        break;
                }
            }

            if (_pane is Pane.Match or Pane.Sources or Pane.KeptOut)
            {
                Next(side);
            }
        }
    }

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
