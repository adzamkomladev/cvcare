using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class ProfileImportTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Prefill_needs_explicit_confirmation_before_disk_changes()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts);
        host.Click("Import CV", Role.Button);
        host.Settle();
        host.Click("Source text", Role.TextField);
        host.Type("Ada Example");
        host.Settle();
        host.Click("Prefill for review", Role.Button);
        host.Settle();
        Assert.False(File.Exists(_folder.Data.ProfileFile));
        host.Click("Save", Role.Button);
        host.WaitFor(() => File.Exists(_folder.Data.ProfileFile));
    }

    [Fact]
    public async Task Dropping_a_cv_updates_the_guide_and_only_saves_the_reviewed_fields_on_request()
    {
        string path = Path.Combine(_folder.Data.Path, "resume.txt");
        CancellationToken token = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(path, """
            Ada Example
            ada@example.org
            Experience
            2021/03 – Present
            Remote, UK
            Engineer
            Example Ltd
            •Built an API
            for clients.
            """, token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts);
        host.Settle();
        host.DropFiles(600, 400, [path]);
        host.Settle();
        host.Click("Prefill for review", Role.Button);
        host.Settle();
        Assert.NotEmpty(host.FindAll("Next, your skills"));
        Assert.False(File.Exists(_folder.Data.ProfileFile));
        host.Click("Experience", Role.Tab);
        host.Settle();
        Assert.NotEmpty(host.FindAll("Engineer", Role.Button));
        host.Click("Save", Role.Button);
        host.WaitFor(() => File.Exists(_folder.Data.ProfileFile));
        var profile = await new ProfileStore(_folder.Data).LoadAsync(token);
        Assert.Equal("Built an API for clients.", Assert.Single(Assert.Single(profile.Roles).Achievements).Text);
    }
}
