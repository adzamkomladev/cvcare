using CvCare.Desktop.Look;

namespace CvCare.Desktop;

public sealed partial class CvCareApp
{
    private void ScheduleDiscovery()
    {
        if (!_loaded || _closing || !_discover.HasSchedule)
        {
            return;
        }

        if (_discover.Polling)
        {
            At(_discover.NextPoll, PollSearchesCommand);
        }

        using (TrayIcon(Brand.Mark, "CV Care scheduled searches", ShowWindowCommand))
        {
            MenuItem("Show CV Care", ShowWindowCommand);
            int unread = _workspace.Preferences.Discovery.Unread;
            MenuItem(unread == 0 ? "Open Discover" : Format($"Open Discover · {unread} new"), DiscoverCommand)
                .Disabled(_switching);
        }
    }

    [Command]
    private void ShowWindow() => Window.Raise();

    [Command]
    private void Discover()
    {
        Window.Raise();
        Open(Section.Discover);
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
