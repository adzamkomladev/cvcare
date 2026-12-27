using System.Text.Json.Nodes;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Import;
using CvCare.Infrastructure.Paper;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class TemplateTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Each_preset_exports_a_readable_pdf_and_preserves_checked_sources()
    {
        Paper paper = new();
        Assert.Equal(8, TemplateCatalog.BuiltIn.DistinctBy(t => t.Style).Count());
        Assert.Equal(8, TemplateCatalog.BuiltIn.DistinctBy(t => t.Name).Count());
        foreach (Template layout in TemplateCatalog.BuiltIn)
        {
            Assert.True(layout.Style.Valid);
            CvDocument original = Editions.Create(Sample.Cv, PaperStyle.Classic);
            CvDocument document = Editions.Create(Sample.Cv, layout);
            Assert.Equal(original.Header, document.Header);
            Assert.Equivalent(original.Sections.OrderBy(s => s.Title).ToArray(),
                document.Sections.OrderBy(s => s.Title).ToArray(), strict: true);
            Assert.NotEmpty(paper.Plan(document).Pages[0].Texts);
            string path = Path.Combine(_folder.Data.Path, layout.Name + ".pdf");
            await paper.ExportAsync(document, path, Token);
            ReadResult result = await new ResumeReader().ReadAsync(path, Token);
            Assert.True(result is SourceText);
            if (result is SourceText text)
            {
                Assert.Contains("Ada Example", text.Text);
                Assert.Contains("Kubernetes", text.Text);
                Assert.Contains("Acme", text.Text);
                Assert.DoesNotContain("Led everything", text.Text);
            }
        }
    }

    [Fact]
    public async Task The_default_keeps_sidebar_placements_and_order_after_the_named_template_is_removed()
    {
        PreferencesStore store = new(_folder.Data);
        Template custom = new("My layout", PaperStyle.Modern)
        {
            Order = ["Projects", "Skills", "Experience"],
            Sidebar = ["Summary", "Skills"],
        };
        await store.SaveAsync(TemplateCatalog.WithDefault(new Preferences(), custom), Token);
        Template restored = TemplateCatalog.Default(await store.LoadAsync(Token));
        Assert.True(restored.SameLayout(custom));
        CvDocument document = Editions.Create(Sample.Cv, restored);
        Assert.Equal(["Skills", "Experience", "Summary", "Education"], document.Sections.Select(s => s.Title));
        Assert.Equal(["Skills", "Summary"], document.Sections.Where(s => s.Sidebar).Select(s => s.Title));
        Assert.DoesNotContain("Projects", Editions.Markdown(document));
    }

    [Fact]
    public async Task Older_preferences_still_put_education_and_skills_in_the_sidebar()
    {
        PreferencesStore store = new(_folder.Data);
        await store.SaveAsync(new Preferences { Templates = [new Template("Previous", PaperStyle.Modern)] }, Token);
        string path = Path.Combine(_folder.Data.Path, "preferences.json");
        JsonNode json = JsonNode.Parse(await File.ReadAllTextAsync(path, Token))!;
        json["data"]!.AsObject().Remove("defaultSidebar");
        json["data"]!["templates"]![0]!.AsObject().Remove("sidebar");
        await File.WriteAllTextAsync(path, json.ToJsonString(), Token);

        Preferences previous = await store.LoadAsync(Token);
        Assert.Equal(["Education", "Skills"], previous.DefaultSidebar);
        Assert.Equal(["Education", "Skills"], Assert.Single(previous.Templates).Sidebar);
    }
}
