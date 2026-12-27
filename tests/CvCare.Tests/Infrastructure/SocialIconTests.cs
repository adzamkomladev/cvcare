using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Import;
using CvCare.Infrastructure.Paper;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class SocialIconTests
{
    private const string Links = "github.com/ada · https://www.linkedin.com/in/ada · x.com/ada";
    private static CvDocument Document(string text, bool show = true, Ink kind = Ink.Contact) =>
        new([new Paragraph(kind, text)], [], PaperStyle.Classic with { SocialIcons = show });

    [Fact]
    public async Task Logos_print_beside_the_links_but_are_absent_from_copied_and_extracted_text()
    {
        using TemporaryFolder folder = new();
        Paper paper = new();
        CvDocument document = Document(Links);
        string path = Path.Combine(folder.Data.Path, "links.pdf");
        CancellationToken token = TestContext.Current.CancellationToken;

        PrintPlan plan = paper.Plan(document);
        Assert.Null(plan.ExportProblem);
        var words = Assert.Single(plan.Pages).Texts;
        Assert.Equal(["\uF09B", "\uF08C", "\uE61B"], words.Where(w => w.Face == PrintFace.Social).Select(w => w.Text));
        Assert.Equal(Links, Editions.Markdown(document).Trim());
        await paper.WriteAsync(plan, path, token);
        ReadResult read = await new ResumeReader().ReadAsync(path, token);
        string extracted = read is SourceText source ? source.Text : "";
        Assert.Equal(Links, string.Join(' ', extracted.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
    }

    [Theory]
    [InlineData("github.com/ada", false, Ink.Contact)]
    [InlineData("linkedin.com/in/ada", true, Ink.Body)]
    [InlineData("me@github.com github.com.evil.example/ada https://github.com@elsewhere.example/ada", true, Ink.Contact)]
    [InlineData("ftp://github.com/user https://example.com/github.com/user", true, Ink.Contact)]
    public void Plain_text_and_unrecognized_hosts_are_untouched(string text, bool show, Ink kind)
    {
        PrintPlan plan = new Paper().Plan(Document(text, show, kind));
        Assert.Null(plan.ExportProblem);
        Assert.DoesNotContain(plan.Pages.SelectMany(p => p.Texts), word => word.Face == PrintFace.Social);
    }

    [Fact]
    public void Pasted_brand_icons_still_work_without_automatic_icons_and_are_never_added_twice()
    {
        foreach (bool show in new[] { false, true })
        {
            var plan = new Paper().Plan(Document("\uF09B github.com/ada · \uF0E1linkedin.com/in/ada", show));
            Assert.Null(plan.ExportProblem);
            Assert.Equal(2, plan.Pages.SelectMany(p => p.Texts).Count(w => w.Face == PrintFace.Social));
        }
    }

    [Fact]
    public void All_supported_contact_hosts_have_a_glyph_in_the_bundled_font()
    {
        const string Hosts = "github.com linkedin.com gitlab.com bitbucket.org stackoverflow.com codepen.io dev.to " +
            "kaggle.com behance.net dribbble.com medium.com x.com twitter.com bsky.app mastodon.social instagram.com " +
            "facebook.com youtube.com youtu.be tiktok.com twitch.tv pinterest.com reddit.com discord.gg t.me wa.me";
        string[] links = [.. Hosts.Split(' ').Select(host => host + "/ada")];
        PrintPlan plan = new Paper().Plan(Document(string.Join(' ', links)));
        Assert.Null(plan.ExportProblem);
        Assert.Equal(links.Length, plan.Pages.SelectMany(p => p.Texts).Count(w => w.Face == PrintFace.Social));
    }

    [Fact]
    public void A_link_wraps_with_its_logo()
    {
        string text = string.Join(' ', Enumerable.Repeat("https://GitHub.com/ada-example", 7));
        PrintPlan plan = new Paper().Plan(Document(text));
        var rows = plan.Pages.SelectMany(p => p.Texts).GroupBy(w => w.Baseline).ToList();
        Assert.True(rows.Count > 1);
        Assert.All(rows, row =>
        {
            Assert.NotEqual(PrintFace.Social, row.Last().Face);
            Assert.True(row.Last().X + row.Last().Width <= plan.Width - 38.99f);
        });
    }
}
