using CvCare.Application.Export;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Paper;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class PreviewTests
{
    [Fact]
    public void A_hidden_preview_only_lays_out_the_latest_edit_when_opened()
    {
        using TemporaryFolder folder = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        RecordingPaper paper = new();
        using HeadlessHost host = folder.Open(fonts, paper, width: 680);
        host.Press("General CV", Role.Tab);
        host.Click("Headline", Role.TextField);
        host.Type("Engineer");
        host.Settle();
        Assert.Equal(0, paper.RenderThread);
        host.Press("Preview");
        host.WaitFor(() => paper.Headline == "Engineer");
    }

    [Fact]
    public void Link_icons_can_be_switched_on_and_off_without_editing_contact_text()
    {
        using TemporaryFolder folder = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        RecordingPaper paper = new();
        using HeadlessHost host = folder.Open(fonts, paper);
        host.Press("General CV", Role.Tab);
        host.Click("Contact", Role.TextField);
        host.Type("github.com/ada linkedin.com/in/ada");
        host.Settle();
        string? before = host.Find("Contact", Role.TextField).Value;
        Assert.Equal(0, paper.Icons);
        host.Click("Show social icons", Role.Checkbox);
        host.Settle();
        Assert.Equal(2, paper.Icons);
        Assert.Empty(host.Check());
        host.Click("Show social icons", Role.Checkbox);
        host.Settle();
        Assert.Equal(0, paper.Icons);
        Assert.Equal(before, host.Find("Contact", Role.TextField).Value);
    }

    [Fact]
    public void A_missing_glyph_is_reported_on_the_preview_before_saving()
    {
        using TemporaryFolder folder = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = folder.Open(fonts, new RecordingPaper());
        host.Press("General CV", Role.Tab);
        host.Click("Headline", Role.TextField);
        host.Type("Name \uE777");
        const string Message = "The PDF fonts can't show U+E777. Edit that character before exporting.";
        host.WaitFor(() => host.FindAll(Message).Count > 0);
        Assert.NotEmpty(host.FindAll(Message));
    }

    [Fact]
    public void Print_layout_runs_off_the_editor_thread_and_renders_the_latest_edit()
    {
        using TemporaryFolder folder = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        RecordingPaper paper = new();
        using HeadlessHost host = folder.Open(fonts, paper);
        int editor = Environment.CurrentManagedThreadId;
        host.Click("General CV", Role.Tab);
        host.Settle();
        Assert.NotEmpty(host.FindAll("Print preview"));
        Assert.NotEqual(editor, paper.RenderThread);
        host.Click("Headline", Role.TextField);
        host.Type("Engineer");
        host.Settle();
        Assert.Equal("Engineer", paper.Headline);
        Assert.NotEqual(editor, paper.RenderThread);
    }

    private sealed class RecordingPaper : IPaper
    {
        public int RenderThread { get; private set; }
        public string? Headline { get; private set; }
        public int Icons { get; private set; }

        public PrintPlan Plan(CvDocument document)
        {
            RenderThread = Environment.CurrentManagedThreadId;
            Headline = document.Header.Single(p => p.Kind == Ink.Headline).Text;
            PrintPlan plan = new Paper().Plan(document);
            Icons = plan.Pages.SelectMany(p => p.Texts).Count(t => t.Face == PrintFace.Social);
            return plan;
        }

        public Task WriteAsync(PrintPlan plan, string path, CancellationToken cancellation) =>
            throw new NotSupportedException();
    }
}
