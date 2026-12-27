using CvCare.Application.Ai;
using CvCare.Application.Tailoring;
using CvCare.Desktop.Components;

namespace CvCare.Desktop.Tailoring;

/// <summary>The same choices follow the advert through each revision.</summary>
internal sealed partial class WritingChoices : View
{
    public TailoringOptions Options { get; private set; } = new();

    protected override void Render()
    {
        using (Column(id: "writing").Gap(12).FillWidth())
        {
            using (Column().Gap(4))
            {
                Text("AI effort").Bold();
                using (CurrentUi.Options("AI effort"))
                {
                    Segment("Auto", Options.Effort is null, AutoCommand, id: -1);
                    foreach (Effort effort in Enum.GetValues<Effort>())
                    {
                        Segment(effort.ToString(), Options.Effort == effort,
                            ChooseEffortCommand(effort), id: (int)effort);
                    }
                }

                Text("Higher effort can take longer and cost more.")
                    .Small().Muted().Wrap();
            }

            using (Column().Gap(4))
            {
                Text("Level of detail").Bold();
                using (CurrentUi.Options("Level of detail"))
                {
                    foreach (Detail detail in Enum.GetValues<Detail>())
                    {
                        Segment(detail.ToString(), Options.Detail == detail, LengthCommand(detail), id: (int)detail);
                    }
                }

                Text(Options.Detail switch
                {
                    Detail.Concise => "One summary sentence and one or two key points per role.",
                    Detail.Detailed => "Up to three summary sentences and six points per role.",
                    _ => "A short summary and up to four points per role.",
                }).Small().Muted().Wrap();
            }
        }
    }

    [Command]
    private void Auto() => Options = Options with { Effort = null };

    [Command]
    private void ChooseEffort(Effort effort) => Options = Options with { Effort = effort };

    [Command]
    private void Length(Detail detail) => Options = Options with { Detail = detail };
}
