using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Import;
using CvCare.Infrastructure.Paper;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class PdfExportTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("Missing \U0010FFFF")]
    [InlineData("Embedded\0separator")]
    [InlineData("Dangling \u200D")]
    [InlineData("Invalid \uFFFD")]
    public async Task Unprintable_characters_do_not_silently_drop_words_or_overwrite_a_file(string text)
    {
        string path = Path.Combine(_folder.Data.Path, "previous.pdf");
        await File.WriteAllTextAsync(path, "existing", Token);
        CvDocument document = new([new Paragraph(Ink.Name, text)], [], PaperStyle.Classic);
        Paper paper = new();
        var plan = paper.Plan(document);
        Assert.Single(plan.Pages);
        Assert.NotNull(plan.ExportProblem);
        await Assert.ThrowsAsync<StorageException>(() => paper.ExportAsync(document, path, Token));
        Assert.Equal("existing", await File.ReadAllTextAsync(path, Token));
        Assert.Empty(Directory.GetFiles(_folder.Data.Path, "*.tmp"));
    }

    [Theory]
    [InlineData("Zoë ɛ ɔ ŋ • €")]
    [InlineData("Cafe\u0301 — résumé")]
    [InlineData("C# / (R&D) <API> [A+B] 99% $10 \\")]
    [InlineData("Email ✉ Mobile 📱 Phone ☎")]
    [InlineData("Engineer 👩‍💻 😀 🚀")]
    [InlineData("東京 日本語")]
    [InlineData("Backend engineer 王明 SDK")]
    [InlineData("أحمد علي")]
    [InlineData("שלום עולם")]
    [InlineData("नमस्ते दुनिया")]
    [InlineData("Dvořák — सुमित — 2026")]
    public async Task Fallback_names_remain_searchable(string name)
    {
        string path = Path.Combine(_folder.Data.Path, "mixed.pdf");
        CvDocument document = new([new Paragraph(Ink.Name, name)], [], PaperStyle.Classic);
        Paper paper = new();
        Assert.Null(paper.Plan(document).ExportProblem);
        await paper.ExportAsync(document, path, Token);
        ReadResult result = await new ResumeReader().ReadAsync(path, Token);
        Assert.Equal(name, result is SourceText text ? text.Text.Trim() : "");
    }

    [Fact]
    public async Task More_than_one_hundred_distinct_characters_share_a_searchable_font_map()
    {
        string path = Path.Combine(_folder.Data.Path, "many-symbols.pdf");
        string text = string.Concat(Enumerable.Range('!', 94).Select(i => (char)i)) + "ÁÅÈŞßïçΩΛЖЯЯД";
        CvDocument document = new([new Paragraph(Ink.Contact, text)], [], PaperStyle.Classic);
        await new Paper().ExportAsync(document, path, Token);
        ReadResult read = await new ResumeReader().ReadAsync(path, Token);
        string result = read is SourceText source ? source.Text : "";
        Assert.Equal(text, string.Concat(result.Where(c => !char.IsWhiteSpace(c))));
    }

    [Fact]
    public void Wrapped_right_to_left_lines_keep_their_word_order_in_justified_templates()
    {
        const string phrase = "أحمد علي";
        string text = string.Join(' ', Enumerable.Repeat(phrase, 24));
        PaperItem item = new([new Paragraph(Ink.Body, text)]);
        var style = PaperStyle.Classic with { Alignment = Alignment.Justify };
        PrintPlan plan = new Paper().Plan(new CvDocument([], [new PaperSection("Names", false, [item])], style));
        PrintText[] lines = [.. plan.Pages.SelectMany(p => p.Texts).Where(t => t.Face == PrintFace.Extended)];
        Assert.Null(plan.ExportProblem);
        Assert.True(lines.Length > 1);
        Assert.StartsWith(phrase, lines[0].Text, StringComparison.Ordinal);
        Assert.Equal(text, string.Join(' ', lines.Select(t => t.Text)));
    }

    [Fact]
    public async Task Multilingual_pages_share_subsets_without_losing_later_letters()
    {
        string path = Path.Combine(_folder.Data.Path, "many.pdf");
        Paper paper = new();
        string[] names = ["東京", "王明", "林美玲", "أحمد علي", "👩‍💻", "नमस्ते दुनिया"];
        PaperItem[] items = [.. names.SelectMany(name => Enumerable.Repeat(
            new PaperItem([new Paragraph(Ink.Body, name)]), 12))];
        PrintPlan plan = paper.Plan(new CvDocument([], [new PaperSection("Names", false, items)], PaperStyle.Classic));
        Assert.Null(plan.ExportProblem);
        Assert.True(plan.Pages.Count > 1);
        Assert.Contains(plan.Pages.SelectMany(page => page.Texts), t => t.Face == PrintFace.EastAsian);
        await paper.WriteAsync(plan, path, Token);
        Assert.True(new FileInfo(path).Length < 1_000_000);
        ReadResult result = await new ResumeReader().ReadAsync(path, Token);
        string extracted = result is SourceText read ? read.Text : "";
        Assert.All(names, name => Assert.Contains(name, extracted, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Cancelling_a_prepared_export_leaves_the_previous_file_alone()
    {
        string path = Path.Combine(_folder.Data.Path, "existing.pdf");
        await File.WriteAllTextAsync(path, "old", Token);
        Paper paper = new();
        PrintPlan plan = paper.Plan(Editions.Create(Sample.Cv, PaperStyle.Modern));
        using CancellationTokenSource cancel = new();
        await cancel.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => paper.WriteAsync(plan, path, cancel.Token));
        Assert.Equal("old", await File.ReadAllTextAsync(path, Token));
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
