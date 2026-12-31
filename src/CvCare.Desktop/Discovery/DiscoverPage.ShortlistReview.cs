using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private ShortlistReview? _draftReview;
    private ReviewNotes? _advice;

    [Command]
    private void PreviewShortlist()
    {
        CloseShortlist();
        PrepareModels();
        var rows = _assessing is null ? _columns : _rows.Where(r => r.Match.Job.Identity == _assessing);
        _draftReview = new([.. rows.Select(r => r.Assessment)], SourceLine);
        foreach (var (index, field) in _draftReview.Fields.Index())
        {
            if (field.Optional)
            {
                _omitted.Add(index);
            }
        }
    }

    [Command]
    private void CloseShortlist()
    {
        _draftReview = null;
        _advice = null;
        ResetBrief();
    }

    private void ShowShortlistReview(ShortlistReview draft)
    {
        using (Sheet("shortlist-review", 14))
        {
            using (Row().WrapItems().ItemsCenter().Gap(10))
            {
                Text(_advice is null ? "Review with AI" : "What to check first").AsHeading().Grow().Wrap();
                Button("Close review", CloseShortlistCommand, ButtonKind.Ghost).Disabled(Busy);
            }
            if (_advice is { } notes)
            {
                Text("AI picked one excerpt per job. Closed jobs, past deadlines and required conflicts still take lower priority.")
                    .Small().Muted().Wrap();
                foreach (var field in notes.Priorities)
                {
                    var fit = draft.Jobs[field.Job];
                    using (Column(id: field.Job).Gap(7))
                    {
                        Rule();
                        Text(fit.Job.Title).Bold().Wrap();
                        if (field.Text != fit.Job.Title)
                        {
                            Text($"{field.Label} · {field.Text}").Small().Muted().Wrap();
                        }
                        Text(field.Question).Wrap();
                        Text($"Next step · {fit.Next}").Bold().Wrap();
                    }
                }
                return;
            }

            if (_connections.Length == 0)
            {
                Text("Choose a provider in Settings to request an AI review.").Wrap();
                return;
            }

            Text("Choose excerpts for a one-time review. Keep at least one job detail per role.").Wrap();
            ReviewConnection();
            foreach (var (job, fit) in draft.Jobs.Index())
            {
                using (Column(id: job).Gap(8))
                {
                    Rule();
                    Text(fit.Job.Title).Bold().Wrap();
                    foreach (var (i, field) in draft.Fields.Index())
                    {
                        if (field.Job == job)
                        {
                            using (Row(id: i).Gap(10).WrapItems())
                            {
                                Checkbox(field.Label, !_omitted.Contains(i), OmitCommand(i)).Width(184).Disabled(Busy);
                                Text(field.Text).Small().Grow().Wrap();
                            }
                        }
                    }
                }
            }
            if (_briefProblem is not null)
            {
                Text(_briefProblem).Wrap();
            }
            if (_work is not null)
            {
                Button("Cancel review", StopCommand).AlignSelf(Align.Start);
            }
            else
            {
                Button("Send once", RequestShortlistCommand, ButtonKind.Primary).AlignSelf(Align.Start)
                    .Disabled(Busy || !draft.Ready(_omitted));
            }
        }
    }

    [Command]
    private async void RequestShortlist()
    {
        if (Busy || _draftReview is not { } draft || _advice is not null)
        {
            return;
        }
        using CancellationTokenSource work = new();
        _work = work;
        _briefProblem = null;
        try
        {
            var result = await draft.AskAsync(services.Providers, _connections[_adviser.Selected], _omitted, _today, work.Token);
            if (_draftReview == draft && result is ReviewNotes notes)
            {
                _advice = notes;
            }
            else if (result is AiFailure failure)
            {
                _briefProblem = failure.Message;
            }
        }
        catch (OperationCanceledException) when (work.IsCancellationRequested)
        {
            _briefProblem = "Review cancelled.";
        }
        finally
        {
            _work = null;
        }
    }
}
