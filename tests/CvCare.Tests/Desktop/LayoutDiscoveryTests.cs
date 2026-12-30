using CvCare.Desktop.Look;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class LayoutDiscoveryTests
{
    [Fact]
    public void Large_text_gives_the_protection_status_and_version_their_own_lines()
    {
        using TemporaryFolder folder = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, textScale: 1.5f);
        host.Press("Discover", Role.Tab);
        var status = Assert.Single(host.FindAll($"Sample data · CV Care {Brand.Version}")).Bounds;
        // This is one accessible button. Two scaled captions need more than the old single-line height.
        Assert.True(status.Height >= 50);
        Assert.Empty(host.Check());
    }

    [Fact]
    public void An_invalid_search_name_shows_the_warning_next_to_the_field_on_a_short_window()
    {
        using TemporaryFolder folder = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts);
        host.Resize(1160, 680);
        host.Settle();
        host.Press("Discover", Role.Tab);
        host.Click("Job search", Role.TextField);
        host.Type("Remote jobs");
        host.Press("Save search");
        host.Click("Search name", Role.TextField);
        host.Type(new string('X', 65));
        host.Press("Save changes");
        const string message = "Give this search a unique name up to 64 characters and keep the search and focus under 4,000 characters.";
        var warning = host.FindAll(message).First().Bounds;
        var name = host.FindAll("Search name").Last().Bounds;
        Assert.InRange(warning.Y, 100, 600);
        Assert.InRange(name.Y - warning.Y, 0, 160);
        host.Press("Cancel");
        Assert.Empty(host.FindAll(message));
    }
}
