using CvCare.Application.Ports;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Import;
using CvCare.Infrastructure.Paper;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class PdfPrototypeTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("Missing \U0001F600")]
    [InlineData("Embedded\0separator")]
    public async Task Unprintable_characters_do_not_silently_drop_words_or_overwrite_a_file(string text)
    {
        string path = Path.Combine(_folder.Data.Path, "previous.pdf");
        await File.WriteAllTextAsync(path, "existing", Token);
        CvDocument document = new([new Paragraph(Ink.Name, text)], [], PaperStyle.Classic);
        Paper paper = new();
        Assert.Single(paper.Plan(document).Pages);
        await Assert.ThrowsAsync<StorageException>(() => paper.ExportAsync(document, path, Token));
        Assert.Equal("existing", await File.ReadAllTextAsync(path, Token));
        Assert.Empty(Directory.GetFiles(_folder.Data.Path, "*.tmp"));
    }

    [Fact]
    public async Task Concurrent_imports_and_exports_preserve_embedded_text_and_do_not_share_document_handles()
    {
        Paper paper = new();
        await Task.WhenAll(Enumerable.Range(0, 5).Select(async i =>
        {
            string path = Path.Combine(_folder.Data.Path, $"{i}.pdf");
            string name = $"Zoë Łukasz – Αθήνα Київ {i}";
            CvDocument document = new([new Paragraph(Ink.Name, name)], [], PaperStyle.Classic);
            await paper.ExportAsync(document, path, Token);
            byte[] bytes = await File.ReadAllBytesAsync(path, Token);
            Assert.True(bytes.AsSpan().IndexOf("/FontFile2"u8) >= 0);
            ReadResult result = await new ResumeReader().ReadAsync(path, Token);
            Assert.True(result is SourceText text && text.Text.Trim() == name);
        }));
    }
}
