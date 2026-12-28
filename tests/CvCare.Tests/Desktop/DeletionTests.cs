using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class DeletionTests
{
    [Fact]
    public async Task Deleting_a_saved_application_also_closes_its_tailoring_result()
    {
        using TemporaryFolder folder = new();
        await new ProfileStore(folder.Data).SaveAsync(Sample.Profile, TestContext.Current.CancellationToken);
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts);
        host.Press("Tailor a CV", Role.Tab);
        host.Click("Job advert", Role.TextField);
        host.Type(Sample.AdvertText);
        host.Settle();
        host.Press("Tailor my CV");
        host.WaitForCv();
        host.Press("Save application");
        host.WaitFor(() => host.FindAll("Edit and export").Count > 0);
        host.Press("Applications", Role.Tab);
        host.Press("Open the CV for Globex seeks a platform engineer");
        host.Press("Delete");
        host.Press("Delete");
        host.WaitFor(() => host.FindAll("Your first application").Count > 0);
        host.Press("Tailor a CV", Role.Tab);
        Assert.Empty(host.FindAll("Save application"));
        Assert.NotEmpty(host.FindAll("Job advert"));
        Assert.Empty(Directory.GetFiles(folder.Data.ApplicationsFolder));
    }
}
