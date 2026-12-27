using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

/// <summary>Taking evidence back, and what a saved CV keeps.</summary>
public sealed class EvidenceTests : IDisposable
{
    private const string Shared = "Ran Terraform on Kubernetes for the billing API";
    private readonly TemporaryFolder _folder = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task A_line_two_requirements_rest_on_stays_until_both_let_go()
    {
        await _folder.PrepareAsync(Token);
        ScriptedModel model = ScriptedModel.Working().On(ScriptedModel.Match, """{"matches":[]}""");
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: new OneModel(model));
        host.Tailor(Sample.AdvertText);
        host.Prove("run Kubernetes in production", Shared);
        host.Prove("Terraform is a plus", Shared);

        host.Press("Remove evidence: run Kubernetes in production");
        Assert.Contains(Shared, await LinesAsync());
        host.Press("Remove evidence: Terraform is a plus");
        Assert.DoesNotContain(Shared, await LinesAsync());
    }

    [Fact]
    public async Task Edits_to_a_saved_cv_are_there_when_it_is_opened_again()
    {
        await _folder.PrepareAsync(Token);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, providers: new OneModel(ScriptedModel.Working()));
        host.Tailor(Sample.AdvertText);
        host.Press("Save application");
        host.WaitFor(() => host.FindAll("Edit and export").Count > 0);
        host.Settle();
        host.Press("Edit and export");
        host.TypeInto("Name", "Edited name");
        host.Settle();
        host.Press("Save draft");
        host.WaitFor(() => host.FindAll("Draft saved").Count > 0);
        host.Press("Tailor a CV", Role.Tab);
        host.Press("Edit and export");

        Assert.Equal("Edited name", host.Find("Name", Role.TextField).Value);
    }

    private async Task<IEnumerable<string>> LinesAsync() =>
        (await new ProfileStore(_folder.Data).LoadAsync(Token)).Roles[0].Achievements.Select(line => line.Text);
}
