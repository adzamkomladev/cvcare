using CvCare.Application.Discovery;
using CvCare.Desktop.Look;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private Opportunity? _actionsFor;

    private void JobRow(Listing row)
    {
        var job = row.Match.Job;
        using (Column(id: job.Url, role: Role.ListItem).Gap(8).FillWidth())
        {
            using (Row().Gap(12).ItemsCenter().WrapItems())
            {
                Text(job.Title).AsHeading().Grow().MinWidth(180);
                using (Row().Gap(4).ItemsCenter())
                {
                    string action = row.Kept ? "Unsave" : "Save";
                    Button(row.Kept ? Icons.Check : Symbols.Bookmark, row.Kept ? "Saved" : "Save", SaveCommand(job),
                        ButtonKind.Ghost, label: $"{action} {job.Title}").Disabled(Busy)
                        .Tooltip(row.Kept ? "Remove from saved jobs" : "Save this job");
                    JobMenu(job, row.Kept);
                }
            }

            if (_screen != Screen.Results && job.Origin is { } origin)
            {
                Text($"{origin.Search} · {origin.Cv}").Small().Muted().Wrap();
            }

            LinkedApplications(row);
            if (_detail == job.Identity || _manage == job.Identity)
            {
                SavedStatus(job);
                return;
            }
            if (job.Check?.Latest is null)
            {
                Text(job.Excerpt).Wrap().LineHeight(1.45f);
            }
            using (Row().Gap(16).WrapItems().ItemsCenter())
            {
                if (ActiveProfile is not null || _order.Selected == (int)JobOrder.BestForMe)
                {
                    var fit = row.Assessment;
                    if (ActiveProfile is not null)
                    {
                        Text(PreferenceSummary(fit)).Small().Wrap();
                    }
                    else
                    {
                        TermHints(row);
                    }
                    Button(fit.Next, AssessJobCommand(job), ButtonKind.Link, label: $"Assess {job.Title}").Disabled(Busy);
                }
                else
                {
                    TermHints(row);
                }
            }

            using (Row().Gap(12).WrapItems().ItemsCenter().Justify(Justify.SpaceBetween))
            {
                using (Row().Gap(10).WrapItems().ItemsCenter().Share().MinWidth(170))
                {
                    Button(row.Host, VisitCommand(job), ButtonKind.Link, label: $"Open source for {job.Title}").Tooltip(job.Url);
                    SourceStatus(row.Match);
                }

                ReviewButton(job);
            }

            if (Saved)
            {
                SavedStatus(job);
            }
            else if (!row.Kept && Kept.Suggest(job) is { } possible)
            {
                Text($"Possible match with {possible.Title} · save to compare sources").Small().Wrap();
            }

            if (_comparing == job)
            {
                Comparison(row.Match);
            }

            if (_review?.Identity == job.Identity)
            {
                Rule();
                Text(_text.Length == 0 ? "Couldn’t read the page. Open the source and paste the advert in Tailor a CV." : _text)
                    .Wrap().LineHeight(1.5f);
                Button(row.Linked.Length > 0 ? "Start a separate application" : "Open in Tailor a CV", TailorCommand(job),
                    ButtonKind.Primary).AlignSelf(Align.Start).Disabled(Busy);
            }
        }
    }

    private void SourceStatus(JobComparison match)
    {
        var job = match.Job;
        bool advertDate = match.Signals.Reviewed || job.ReviewedDate is not null;
        if (_review?.Identity == job.Identity || job.Check is null && (match.Signals.Deadline is null || advertDate))
        {
            string status = job.IsSummary ? "AI summary · check source" : "Search excerpt only";
            Text(_review?.Identity == job.Identity ? Verification(job) : status).Small().Muted().Wrap();
        }

        if (match.Signals.Deadline is { } date)
        {
            string due = (date.DayNumber - _today.DayNumber) switch
            {
                < 0 => "Deadline passed",
                0 => "Closes today",
                1 => "Closes tomorrow",
                _ => "Closes",
            };
            string source = job.Check?.Pending == true ? "Unconfirmed" : advertDate ? "Advert" : job.IsSummary ? job.DateSource : "Search excerpt";
            if (job.Check?.Pending == true)
            {
                due = "Earliest date";
            }
            Text($"{due} · {date:d MMM yyyy} · {source}").Small().Bold(date.DayNumber - _today.DayNumber <= 7).Wrap();
        }

        if (match.Downranked is { } term && _order.Selected == 0)
        {
            Text($"Lower priority · {term}").Small().Muted().Wrap();
        }
    }

    private void ReviewButton(Opportunity job)
    {
        if (_checking?.Identity == job.Identity)
        {
            Button("Cancel", StopCommand);
        }
        else if (_review?.Identity == job.Identity)
        {
            Button("Hide advert", HideCommand);
        }
        else
        {
            Button("Review advert", ReviewCommand(job), label: $"Review {job.Title}").Disabled(Busy)
                .Tooltip("Fetch this page directly from your device");
        }
    }

    private void JobMenu(Opportunity job, bool kept)
    {
        bool open = _actionsFor == job;
        using (MenuButton("More", open, ActionsCommand(job)).Label($"More actions for {job.Title}").Disabled(Busy))
        {
            if (open)
            {
                using (Menu(PopupPlacement.BelowEnd).OnDismiss(CloseActionsCommand))
                {
                    MenuItem("Why this ranking?", AssessJobCommand(job));
                    MenuItem("Prepare application", PrepareJobCommand(job));
                    MenuItem(_comparing == job ? "Hide comparison" : "Compare CVs", CompareCommand(job));
                    MenuItem("Find similar", SimilarCommand(job));
                    if (Saved)
                    {
                        MenuSeparator();
                        MenuItem("Check history", CheckDetailsCommand(job));
                        MenuItem("Manage sources", ManageCommand(job));
                        if (job.Check is not null)
                        {
                            MenuItem("Clear check history", ClearReadingCommand(job));
                        }
                        MenuItem(job.Archived ? "Restore" : "Archive", ArchiveCommand(job));
                    }
                    if (!kept)
                    {
                        MenuSeparator();
                        MenuItem("Dismiss", DismissCommand(job));
                    }
                }
            }
        }
    }

    [Command]
    private void Actions(Opportunity job) => _actionsFor = _actionsFor == job ? null : job;

    [Command]
    private void CloseActions() => _actionsFor = null;
}
