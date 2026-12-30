namespace CvCare.Tests.Desktop;

internal static class DiscoverySteps
{
    public static void SearchType(this HeadlessHost host, string kind)
    {
        host.Press("Search type", Role.ComboBox);
        host.Press(kind, Role.Option);
    }
}
