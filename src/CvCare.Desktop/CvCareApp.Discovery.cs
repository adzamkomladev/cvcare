namespace CvCare.Desktop;

public sealed partial class CvCareApp
{
    private void ScheduleDiscovery()
    {
        if (_loaded && !_closing && _discover.Polling)
        {
            At(_discover.NextPoll, PollSearchesCommand);
        }
    }

    [Command]
    private async void PollSearches()
    {
        if (!_closing)
        {
            await _discover.PollAsync(Now);
        }
    }
}
