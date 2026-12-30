using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private RankChoice? _originalChoice;
    private string? _focusForRanking;

    // A mixed list needs one explicit comparison basis. Each listing still names its own search.
    private async void RestoreRanking(Screen screen)
    {
        _rankFile = null;
        _focusForRanking = null;
        if (screen == Screen.Results && _lastSearch is { } spec)
        {
            _rank = new(spec.Source, spec.ApplicationId);
            _rankFile = _lastFile;
            _focusForRanking = spec.Focus;
        }
        else
        {
            var jobs = screen == Screen.Saved ? _spotlight ?? workspace.Preferences.SavedJobs : Data.Inbox;
            _rank = new(CvSource.Profile);
            if (jobs.Count > 0 && jobs[0].Origin is { } origin && jobs.All(job => job.Origin is { } item
                && item.Kind == origin.Kind && item.CvId == origin.CvId
                && (item.Kind != CvSource.Imported || item == origin)))
            {
                _rank = new(origin.Kind, origin.CvId);
                var plan = Data.Plans.FirstOrDefault(p => p.Id == origin.PlanId);
                if (_results?.Jobs.Count > 0 && _results.Jobs[0].Origin == origin)
                {
                    _rankFile = _lastFile;
                    _focusForRanking = _lastSearch?.Focus;
                }
                else if (plan is not null && plan.Spec.Source == origin.Kind && plan.Spec.ApplicationId == origin.CvId)
                {
                    _focusForRanking = plan.Spec.Focus;
                }
            }
        }

        _originalChoice = _rank;
        _listed = null;
        if (_rank.Id is { } id && workspace.History.Find(id) is null)
        {
            await LoadRankAsync(id);
            _listed = null;
        }
    }
}
