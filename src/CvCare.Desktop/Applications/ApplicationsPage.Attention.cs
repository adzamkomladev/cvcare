using CvCare.Application;
using CvCare.Application.Ports;
using CvCare.Desktop.Look;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Applications;

public sealed partial class ApplicationsPage
{
    private AttentionList? _attention;
    private IReadOnlyList<ApplicationSummary>? _summaries;
    private IReadOnlyList<Opportunity>? _saved;
    private DateOnly _listedOn;
    private bool _expanded;

    private void Attention()
    {
        if (_attention is null || _summaries != workspace.Applications || _saved != workspace.Preferences.SavedJobs
            || _listedOn != Today)
        {
            _summaries = workspace.Applications;
            _saved = workspace.Preferences.SavedJobs;
            _listedOn = Today;
            _attention = AttentionList.Build(_summaries, _saved, _listedOn);
        }

        if (_attention.Items.Count == 0 && _attention.Drafts == 0)
        {
            return;
        }

        using (Sheet("attention", 10))
        {
            using (Row().ItemsCenter().Gap(10).WrapItems())
            {
                Text("Needs attention").AsHeading().Grow();
                if (_attention.Drafts > 0)
                {
                    string drafts = _attention.Drafts == 1 ? "Review 1 draft" : $"Review {_attention.Drafts} drafts";
                    Button(drafts, DraftsCommand, ButtonKind.Link);
                }
            }

            foreach (var item in _attention.Items.Take(_expanded ? int.MaxValue : 3))
            {
                if (item.Application is { Next: { } step } job)
                {
                    Rule();
                    using (Row(id: job.Id.Value).ItemsCenter().Gap(10).WrapItems())
                    {
                        using (Column().Gap(3).MinWidth(168).Grow())
                        {
                            Text($"{step.Name} · {step.When(_listedOn)}").Bold().Wrap();
                            Text($"{job.Title} · {job.Company}").Small().Muted().Wrap();
                        }

                        if (step.Kind == ReminderKind.Interview)
                        {
                            Button("Prepare for interview", PractiseCommand(job.Id.Value), label: $"Prepare for {job.Title}");
                        }

                        Button("View progress", ShowTaskCommand(job.Id.Value), label: $"View progress for {job.Title}");
                    }
                }
                else if (item.Vacancy is { } vacancy)
                {
                    Rule();
                    using (Row(id: vacancy.Url).ItemsCenter().Gap(10).WrapItems())
                    {
                        using (Column().Gap(3).MinWidth(168).Grow())
                        {
                            if (vacancy.Check is { Pending: true })
                            {
                                Text($"Check deadline · {item.On:d MMM}").Bold().Wrap();
                            }
                            else
                            {
                                Text($"Closes {item.On:d MMM} · {vacancy.DateSource}").Bold().Wrap();
                            }
                            Text(vacancy.Title).Small().Muted().Wrap();
                        }

                        Button("Review job", SavedCommand(vacancy), label: $"Review saved {vacancy.Title}");
                    }
                }
            }

            if (_attention.Items.Count > 3)
            {
                Button(_expanded ? "Show fewer dates" : "Show all dates", ExpandCommand, ButtonKind.Link).AlignSelf(Align.Start);
            }
        }
    }

    [Command]
    private void Drafts()
    {
        _search.Value = "";
        Filter(ApplicationStatus.Draft);
    }

    [Command]
    private void Practise(string id) => OpenAt(id, progress: true, practice: true);

    [Command]
    private void ShowTask(string id) => OpenAt(id, progress: true);

    [Command]
    private void Saved(Opportunity job)
    {
        saved(job);
        open(Section.Discover);
    }

    [Command]
    private void Expand() => _expanded = !_expanded;
}
