namespace CvCare.Tests.Desktop;

internal static class DiscoverySteps
{
    public static void ReturnFromTray(this HeadlessHost host, string tray)
    {
        host.Press("Profile", Role.Tab);
        host.Press(tray, Role.TrayIcon);
        host.Press("Open Discover · 1 new", Role.MenuItem);
    }

    public static void JobAction(this HeadlessHost host, string title, string action)
    {
        host.Press($"More actions for {title}");
        host.Press(action, Role.MenuItem);
    }

    public static void SearchType(this HeadlessHost host, string kind)
    {
        host.Press("Search type", Role.ComboBox);
        host.Press(kind, Role.Option);
    }
}
