using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

/// <summary>Changing what is on the CV, and in what order.</summary>
public sealed class StudioTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task An_entry_can_be_left_off_and_put_back()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = await OpenAsync(fonts);
        string name = host.FindAll("Title", Role.TextField)[0].Value!;
        Reveal(host, name);
        host.Press($"Hide {name}");

        Assert.Empty(host.Check());
        Assert.NotEmpty(host.FindAll($"Show {name}", Role.Button));
        host.Press("Save draft");
        host.WaitFor(() => host.FindAll("Draft saved").Count > 0);
        var kept = (await new PreferencesStore(_folder.Data).LoadAsync(Token)).General!;
        Assert.Contains(kept.Sections.SelectMany(section => section.Items), item => !item.Visible);

        host.Press($"Show {name}");
        Assert.NotEmpty(host.FindAll($"Hide {name}", Role.Button));
    }

    [Fact]
    public async Task A_new_line_in_a_title_is_a_space_on_the_cv()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = await OpenAsync(fonts);
        host.TextInput.Clipboard = "Lead\nengineer";
        host.Click("Title", Role.TextField);
        host.Key(Keys.A, KeyModifiers.Ctrl);
        host.Key(Keys.V, KeyModifiers.Ctrl);
        host.Settle();

        Assert.NotEmpty(host.FindAll("Lead engineer"));
    }

    // The tools are out of the way until the line is pointed at.
    private static void Reveal(HeadlessHost host, string name)
    {
        SemanticNode title = host.Find("Title", Role.TextField);
        host.PointerMove(title.Bounds.X + 20, title.Bounds.Y + 8);
        host.WaitFor(() => host.FindAll($"Hide {name}", Role.Button).Count > 0);
        host.Settle();
    }

    private async Task<HeadlessHost> OpenAsync(FontLibrary? fonts)
    {
        await new ProfileStore(_folder.Data).SaveAsync(Sample.Profile with { Roles = [Sample.Acme] }, Token);
        HeadlessHost host = _folder.Open(fonts);
        host.Press("General CV", Role.Tab);
        host.Press("Experience");
        return host;
    }
}
