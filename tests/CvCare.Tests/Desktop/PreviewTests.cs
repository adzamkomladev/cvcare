using CvCare.Application.Export;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Paper;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class PreviewTests
{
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

        public PrintPlan Plan(CvDocument document)
        {
            RenderThread = Environment.CurrentManagedThreadId;
            Headline = document.Header.Single(p => p.Kind == Ink.Headline).Text;
            return new Paper().Plan(document);
        }

        public Task WriteAsync(PrintPlan plan, string path, CancellationToken cancellation) =>
            throw new NotSupportedException();
    }
}
