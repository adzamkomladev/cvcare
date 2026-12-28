using System.IO.Compression;
using System.Net;
using CvCare.Application.Export;
using CvCare.Application.Import;
using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Import;
using CvCare.Infrastructure.Paper;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class DocumentTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Selectable_pdf_text_round_trips_through_the_local_importer()
    {
        Paper paper = new();
        CvDocument document = Editions.Create(Sample.Cv, PaperStyle.Modern);
        string path = Path.Combine(_folder.Data.Path, "document.pdf");
        await paper.ExportAsync(document, path, Token);
        if (!OperatingSystem.IsWindows())
        {
            const UnixFileMode Allowed = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            Assert.Equal((UnixFileMode)0, File.GetUnixFileMode(path) & ~Allowed);
            File.SetUnixFileMode(path, Allowed | UnixFileMode.OtherRead);
            await paper.ExportAsync(document, path, Token);
            Assert.Equal((UnixFileMode)0, File.GetUnixFileMode(path) & ~Allowed);
        }

        Assert.True(new FileInfo(path).Length < 1_000_000, "Share font faces across headings and body sizes.");
        ReadResult result = await new ResumeReader().ReadAsync(path, Token);
        Assert.True(result is SourceText);
        if (result is SourceText text)
        {
            Assert.Contains("Ada Example", text.Text);
            Assert.Contains("Kubernetes", text.Text);
            Assert.DoesNotContain("Led everything", text.Text);
            var imported = Prefill.Read(text.Text);
            Assert.Equal("Acme", Assert.Single(imported.Roles).Employer);
            Assert.Equal(Sample.Billing.Text, Assert.Single(imported.Roles[0].Achievements).Text);
            Assert.Equal("Leeds University", Assert.Single(imported.Education).Institution);
            Assert.Equal(["Go", "Kubernetes"], imported.Skills.Select(s => s.Name));
        }
    }

    [Theory]
    [InlineData(Columns.Left, PaperSize.Letter)]
    [InlineData(Columns.Right, PaperSize.A4)]
    [InlineData(Columns.Full, PaperSize.A4)]
    public void Long_text_and_long_words_wrap_to_the_next_page(Columns columns, PaperSize size)
    {
        Paper paper = new();
        CvDocument document = Editions.Create(Sample.Cv, PaperStyle.Modern with { Columns = columns, Size = size });
        PrintPlan plan = paper.Plan(document with
        {
            Sections = [new PaperSection("Publications", true, [new PaperItem([new Paragraph(Ink.Body, new string('A', 6000))])])],
        });
        Assert.True(plan.Pages.Count > 1);
        Assert.All(plan.Pages.SelectMany(page => page.Texts), text =>
        {
            Assert.InRange(text.X, 0, plan.Width);
            Assert.InRange(text.X + text.Width, 0, plan.Width);
            Assert.InRange(text.Baseline, 0, plan.Height);
        });
    }

    [Fact]
    public async Task Word_paragraphs_preserve_both_runs_and_line_boundaries()
    {
        string path = Path.Combine(_folder.Data.Path, "cv.docx");
        using (ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            using StreamWriter writer = new(zip.CreateEntry("word/document.xml").Open());
            writer.Write("""
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                <w:p><w:t>Ada </w:t><w:t>Example</w:t></w:p><w:p><w:t>Skills</w:t></w:p></w:document>
                """);
        }

        Assert.True(await new ResumeReader().ReadAsync(path, Token) is SourceText("Ada Example\nSkills"));
    }

    [Fact]
    public async Task Protected_documents_detect_tampering_and_never_store_the_key()
    {
        string secret = Convert.ToBase64String(new byte[32]);
        DataFolder data = new(_folder.Data.Path, new DocumentCipher(new FakeKeys(secret)));
        ProfileStore profiles = new(data);
        await profiles.SaveAsync(Sample.Profile, Token);
        byte[] bytes = await File.ReadAllBytesAsync(data.ProfileFile, Token);
        Assert.True(DocumentCipher.Encrypted(bytes));
        Assert.False(bytes.AsSpan().IndexOf("Ada Example"u8) >= 0);
        Assert.False(bytes.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(secret)) >= 0);
        Assert.Equivalent(Sample.Profile, await profiles.LoadAsync(Token), strict: true);
        bytes[^1] ^= 1;
        await File.WriteAllBytesAsync(data.ProfileFile, bytes, Token);
        await Assert.ThrowsAsync<StorageException>(() => profiles.LoadAsync(Token));
    }

    [Fact]
    public async Task Saved_layout_edits_notes_and_first_application_date_survive_reopening()
    {
        DataFolder data = new(_folder.Data.Path, new DocumentCipher(new FakeKeys(Convert.ToBase64String(new byte[32]))));
        using CvCare.Application.Workspace workspace = new(new ProfileStore(data), new ApplicationStore(data),
            new PreferencesStore(data), TimeProvider.System);
        CvDocument draft = Editions.Create(Sample.Cv, PaperStyle.Modern);
        await workspace.UpdateAsync(p => p with { General = draft, Templates = [new Template("Mine", draft.Style)] }, Token);
        JobApplication job = await workspace.TrackAsync(new JobPosting("Advert"), new TailoredJob(Sample.Brief, Sample.Cv),
            workspace.Preferences.Templates.Single(), Token);
        await workspace.MoveAsync(job.Id, ApplicationStatus.Applied, Token);
        await workspace.ChangeAsync(job.Id, entry => entry with { Notes = "Friday", Edition = draft }, Token);
        await workspace.MoveAsync(job.Id, ApplicationStatus.Offer, Token);
        await workspace.LoadAsync(Token);
        var listing = Assert.Single(workspace.Applications);
        Assert.Equal("Mine", listing.Layout);
        Assert.Equal(job.Cv.Score, listing.Score);
        Assert.Null(workspace.History.Find(listing.Id));
        await workspace.OpenAsync(listing.Id, Token);
        JobApplication read = Assert.IsType<JobApplication>(workspace.History.Find(listing.Id));
        Assert.NotNull(read.AppliedOn);
        Assert.Equal("Friday", read.Notes);
        Assert.Equivalent(draft, read.Edition, strict: true);
        Assert.Equivalent(draft, workspace.Preferences.General, strict: true);
        Assert.Equal("Mine", Assert.Single(workspace.Preferences.Templates).Name);
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::ffff:10.0.0.9")]
    [InlineData("172.16.5.1")]
    [InlineData("169.254.169.254")]
    [InlineData("fc00::1")]
    [InlineData("::1")]
    [InlineData("2001:db8::1")]
    public void Internal_addresses_are_refused(string address) => Assert.False(AdvertReader.Public(IPAddress.Parse(address)));

    [Fact]
    public void Advert_extraction_removes_script_and_decodes_entities()
    {
        string text = AdvertReader.Extract("<script>bad()</script><p>Java &amp; C#</p>");
        Assert.Equal("Java & C#", text);
    }
}
