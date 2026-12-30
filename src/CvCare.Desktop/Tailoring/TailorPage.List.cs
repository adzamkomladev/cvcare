using CvCare.Application.Tailoring;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Tailoring;

/// <summary>The CVs in hand, over the form that starts another.</summary>
public sealed partial class TailorPage
{
    private void Runs()
    {
        using (Column(id: "runs", role: Role.List, label: "CVs being tailored").Gap(2).Pad(6)
            .Fill(Colors.Surface).Radius(Colors.CardRadius).Border(1, Colors.Border))
        {
            foreach (TailorRun run in _runs)
            {
                Run(run);
            }
        }
    }

    private void Run(TailorRun run)
    {
        using (Row(id: run.Key, role: Role.ListItem).ItemsCenter().PadEnd(6).Radius(10).HoverFill(Colors.Hover))
        {
            using (Row(role: Role.Button, label: $"Open {run.Name}").Description(Status(run))
                .OnClick(OpenCommand(run)).Share().Gap(14)
                .ItemsCenter().PadX(10).PadY(9).Radius(10))
            {
                if (run.Busy)
                {
                    float done = run.Queued ? 0 : Done(run);
                    using (CurrentUi.Ring(Rings.Small, "Being tailored", new Arc(Colors.Accent, done)))
                    {
                        Image(Brand.Mark, role: Role.Decoration).Size(18);
                    }
                }
                else
                {
                    CurrentUi.Score(run.Job?.Cv.Score, Rings.Small);
                }

                using (Column().Share().Gap(1))
                {
                    Text(run.Name).Bold().Ellipsis();
                    Text(run.Place.Length > 0 ? Format($"{run.Place} · {Status(run)}") : Status(run)).Small().Muted().Ellipsis();
                }
            }

            if (run.Busy)
            {
                Button("Stop", StopCommand(run), ButtonKind.Ghost, label: $"Stop {run.Name}");
            }
            else
            {
                Button(Icons.Close, AskRemoveCommand(run), ButtonKind.Ghost, label: $"Remove {run.Name}")
                    .Tooltip("Remove from this list").ShowOnHover();
            }
        }
    }

    private string Status(TailorRun run) => run switch
    {
        { Queued: true } => "Waiting for its turn",
        { Busy: true, Step: TailoringStep.ReadingAdvert } => "Reading the advert",
        { Busy: true, Step: TailoringStep.MatchingEvidence } => "Finding your evidence",
        { Busy: true } => "Writing and checking",
        { Problem: { } problem } => problem,
        { Job: null } => "Stopped",
        { Additions: > 0 } => "Ready to tailor again",
        _ when SavedOf(run) is not null => "Saved",
        _ => "Ready to review",
    };

    // A step counts for half while it goes on.
    private static float Done(TailorRun run) => ((int)run.Step + 0.5f) / Enum.GetValues<TailoringStep>().Length;

    public void Forget(CvCare.Domain.Common.JobApplicationId id)
    {
        foreach (TailorRun run in _runs.Where(run => run.SavedAs == id).ToArray())
        {
            Remove(run);
        }
    }

    [Command]
    private void AskRemove(TailorRun run)
    {
        if (Unsaved(run))
        {
            _doomed = run;
        }
        else
        {
            Remove(run);
        }
    }

    [Command]
    private void Remove(TailorRun run)
    {
        Stop(run);
        _runs.Remove(run);
        _doomed = null;
        _open = _open == run ? null : _open;
    }

    /// <summary>Puts a job that couldn't be tailored back in the form.</summary>
    [Command]
    private void Reuse(TailorRun run)
    {
        if (HasInput)
        {
            toasts.Show("Tailor or clear the job in the form first.", NoticeKind.Warning);
            return;
        }

        Remove(run);
        (_advert.Value, _title.Value, _company.Value) = (run.Posting.Text, run.Title, run.Company);
        _source = run.Posting.Source;
        _url.Value = _source?.Url ?? "";
        _template = run.Template;
        _ai.Use(run.Ai.Connection);
    }
}
