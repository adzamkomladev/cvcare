using CvCare.Application.Ports;
using CvCare.Domain.Common;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class StoreTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Preferences_from_before_update_checks_keep_their_settings_and_receive_notifications()
    {
        string path = Path.Combine(_folder.Data.Path, "preferences.json");
        await File.WriteAllTextAsync(path, """{"version":1,"data":{"appearance":"Dark"}}""", Cancellation);
        Preferences preferences = await new PreferencesStore(_folder.Data).LoadAsync(Cancellation);
        Assert.Equal(Appearance.Dark, preferences.Appearance);
        Assert.True(preferences.CheckForUpdates);
    }

    [Fact]
    public async Task Saving_twice_leaves_one_file_and_no_drafts()
    {
        ProfileStore store = new(_folder.Data);
        await store.SaveAsync(Sample.Profile, Cancellation);
        await store.SaveAsync(Sample.Profile with { Headline = "Changed" }, Cancellation);

        Assert.Equal("Changed", (await store.LoadAsync(Cancellation)).Headline);
        Assert.Equal([_folder.Data.ProfileFile], Directory.GetFiles(_folder.Data.Path));
    }

    [Theory]
    [InlineData("""{"version":2,"data":null}""")]
    [InlineData("""{"version":99,"data":{}}""")]
    [InlineData("null")]
    [InlineData("")]
    public async Task A_file_it_does_not_understand_is_refused(string content)
    {
        await File.WriteAllTextAsync(_folder.Data.ProfileFile, content, Cancellation);

        await Assert.ThrowsAsync<StorageException>(() => new ProfileStore(_folder.Data).LoadAsync(Cancellation));
    }

    [Theory]
    [InlineData("skills", "[null]")]
    [InlineData("sections", "[null]")]
    [InlineData("skills", """[{"id":"a1","name":"Duplicate id"}]""")]
    public async Task Invalid_collections_never_reach_the_profile_editor(string name, string value)
    {
        ProfileStore store = new(_folder.Data);
        await store.SaveAsync(Sample.Profile, Cancellation);
        string path = _folder.Data.ProfileFile;
        var doc = System.Text.Json.Nodes.JsonNode.Parse(await File.ReadAllTextAsync(path, Cancellation))!;
        doc["data"]![name] = System.Text.Json.Nodes.JsonNode.Parse(value);
        await File.WriteAllTextAsync(path, doc.ToJsonString(), Cancellation);
        await Assert.ThrowsAsync<StorageException>(() => store.LoadAsync(Cancellation));
    }

    [Theory]
    [InlineData("../profile")]
    [InlineData("")]
    public async Task An_id_cannot_lead_out_of_the_folder(string id) =>
        await Assert.ThrowsAsync<StorageException>(() =>
            new ApplicationStore(_folder.Data).DeleteAsync(new JobApplicationId(id), Cancellation));
}
