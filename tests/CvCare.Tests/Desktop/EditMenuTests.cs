using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class EditMenuTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void A_right_press_on_a_field_offers_to_paste_into_it()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts);
        host.TextInput.Clipboard = "Ada Example";
        host.ContextClick("Full name", Role.TextField);
        host.Settle();
        Assert.Empty(host.Check());
        host.Click("Paste", Role.MenuItem);
        host.Settle();
        Assert.Equal("Ada Example", host.Find("Full name", Role.TextField).Value);
        Assert.Empty(host.FindAll("Paste"));

        host.ContextClick("Full name", Role.TextField);
        host.Click("Select all", Role.MenuItem);
        host.Settle();
        host.ContextClick("Full name", Role.TextField);
        host.Click("Cut", Role.MenuItem);
        host.Settle();
        Assert.Equal("", host.Find("Full name", Role.TextField).Value ?? "");
    }

    [Fact]
    public void Away_from_a_field_there_is_no_menu()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts);
        host.ContextClick(5, 700);
        host.Settle();
        Assert.Empty(host.FindAll("Paste"));
    }
}
