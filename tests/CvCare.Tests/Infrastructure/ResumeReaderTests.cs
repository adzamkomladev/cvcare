using System.IO.Compression;
using CvCare.Application.Ports;
using CvCare.Infrastructure.Import;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class ResumeReaderTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Word_preserves_explicit_line_breaks_tabs_and_spaces_between_runs()
    {
        ReadResult result = await WordAsync("""
            <w:p><w:r><w:t>Ada</w:t><w:t xml:space="preserve"> </w:t><w:t>Example</w:t>
            <w:br/><w:t>Skills</w:t><w:cr/><w:t>C#</w:t><w:tab/><w:t>Go</w:t></w:r></w:p>
            <w:p><w:t>Education</w:t></w:p>
            """);
        Assert.True(result is SourceText("Ada Example\nSkills\nC#\tGo\nEducation"));
    }

    [Fact]
    public async Task Word_rejects_excessive_nesting_and_text()
    {
        string nested = string.Concat(Enumerable.Repeat("<w:r>", 300)) + "<w:p><w:t>Ada</w:t></w:p>"
            + string.Concat(Enumerable.Repeat("</w:r>", 300));
        Assert.True(await WordAsync(nested) is ReadFailure);
        Assert.True(await WordAsync($"<w:p><w:t>{new string('x', 100_001)}</w:t></w:p>") is ReadFailure);
    }

    [Theory]
    [InlineData(100_000, true)]
    [InlineData(100_001, false)]
    public async Task Text_at_the_limit_is_accepted_but_never_truncated(int count, bool valid)
    {
        string path = Path.Combine(_folder.Data.Path, "cv.txt");
        await File.WriteAllTextAsync(path, new string('ø', count), Token);
        ReadResult result = await new ResumeReader().ReadAsync(path, Token);
        Assert.Equal(valid, result is SourceText { Text.Length: 100_000 });
    }

    private async Task<ReadResult> WordAsync(string body)
    {
        string path = Path.Combine(_folder.Data.Path, $"{Guid.NewGuid()}.docx");
        using (ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            using StreamWriter writer = new(zip.CreateEntry("word/document.xml").Open());
            writer.Write($"""
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                <w:body>{body}</w:body></w:document>
                """);
        }

        return await new ResumeReader().ReadAsync(path, Token);
    }
}
