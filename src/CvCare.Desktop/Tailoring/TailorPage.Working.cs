using CvCare.Application.Ai;
using CvCare.Application.Tailoring;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Tailoring;

/// <summary>What the page shows while a CV is being made: a small sheet with the steps on it, which then grows into
/// the CV.</summary>
public sealed partial class TailorPage
{
    private const float RingSize = 104;
    private const float MarkSize = 44;
    private const float DotSize = 22;
    private const double Heartbeat = 1.1;
    private const double Squeeze = 0.2;

    private void Working()
    {
        bool offline = workspace.Preferences.Connection.Provider is Provider.Offline;
        using (Column(id: "working").Width(400).AlignSelf(Align.Center).Margin(new Edges(Top: 32)).Pad(32).Gap(24)
            .Fill(Colors.RaisedSurface).Border(1, Colors.Border).Radius(Colors.CardRadius).Shadow(Colors.App<Shades>().PaperShadow)
            .Morph(CvPaper.Sheet))
        {
            Heart();
            using (Column(id: "steps"))
            {
                Stage(TailoringStep.ReadingAdvert, "Reading the advert", "What the job asks for, in its own words");
                Stage(TailoringStep.MatchingEvidence, "Finding your evidence", "Which of your facts answer it");
                Stage(
                    TailoringStep.Writing,
                    offline ? "Choosing your lines" : "Writing, and checking every line",
                    offline ? "Your own words, the best match first" : "What your facts don't back up is kept out");
            }

            Button("Stop", StopCommand).AlignSelf(Align.Center);
        }
    }

    // The brand's heart beats for as long as the work goes on, in a ring that closes as the steps are done.
    private void Heart()
    {
        double beat = Now % Heartbeat;
        bool squeezed = !ReducedMotion && beat < Squeeze;
        if (!ReducedMotion)
        {
            RenderAt(Now - beat + (squeezed ? Squeeze : Heartbeat));
        }

        // A step counts for half while it goes on.
        float done = ((int)_step + 0.5f) / Enum.GetValues<TailoringStep>().Length;
        using (CurrentUi.Ring(RingSize, "Making your CV", new Arc(Colors.Accent, done)).AlignSelf(Align.Center))
        {
            Image(Brand.Mark, role: Role.Decoration).Size(MarkSize).Scale(squeezed ? 1.12f : 1).Animate(Moves.Beat);
        }
    }

    private void Stage(TailoringStep step, string name, string about)
    {
        bool now = _step == step;
        bool done = _step > step;
        using (Row(id: (int)step).Gap(14))
        {
            using (Column().KeepSize().ItemsCenter())
            {
                using (Row().Size(DotSize).KeepSize().JustifyCenter().ItemsCenter().Radius(DotSize / 2)
                    .Fill(done ? Colors.Success : now ? Colors.App<Shades>().AccentSoft : Colors.Well))
                {
                    if (done)
                    {
                        Icon(Icons.Check, role: Role.Decoration).Size(14).TextColor(Colors.Surface);
                    }
                    else
                    {
                        Box(role: Role.Decoration).Size(8).Radius(4).Fill(now ? Colors.Accent : Colors.Track).Scale(now ? 1 : 0.75f);
                    }
                }

                if (step < TailoringStep.Writing)
                {
                    Box(role: Role.Decoration).Width(2).Grow().Fill(done ? Colors.Success : Colors.Border);
                }
            }

            using (Column().Share().Gap(1).PadBottom(step < TailoringStep.Writing ? 22 : 0))
            {
                Text(name).Bold().Muted(!now && !done).Wrap();
                Text(about).Small().Muted().Wrap();
            }
        }
    }
}
