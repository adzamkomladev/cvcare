using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Desktop.Look;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Components;

/// <summary>The pages as they will print, one under the other. They are drawn from the plan the PDF is written from, as
/// words and blocks rather than as a picture: sharp at any size, and nothing to keep in memory but the words.</summary>
internal sealed partial class PrintPreview(IPaper paper) : View
{
    private const string PagesId = "print-pages";
    private const float SheetWidth = 760;

    // Long enough for the page it opens on to have taken the last one's place.
    private const double Beat = 0.1;

    private CvDocument? _next;
    private PrintPlan? _plan;
    private string? _problem;
    private float _width = SheetWidth;
    private double _dealtAt;
    private int _dealt;
    private int _grown;
    private bool _fresh;
    private bool _setting;

    /// <summary>What is on the paper, in words: "A4 · 2 pages".</summary>
    public string Summary => _plan is { } plan
        ? $"{(plan.Width < 600 ? "A4" : "Letter")} · {plan.Pages.Count} {(plan.Pages.Count == 1 ? "page" : "pages")}"
        : "Preparing preview";

    /// <summary>Puts another CV, or the same in another layout, on the desk.</summary>
    public void Show(CvDocument document)
    {
        (_plan, _fresh) = (null, true);
        Update(document);
    }

    /// <summary>Sets the CV on the desk again after an edit. While one is being set only the latest waits.</summary>
    public async void Update(CvDocument document)
    {
        _next = document;
        if (_setting)
        {
            return;
        }

        _setting = true;
        try
        {
            while (_next is { } next)
            {
                _next = null;
                try
                {
                    PrintPlan plan = await Task.Run(() => paper.Plan(next));
                    if (_next is null)
                    {
                        _problem = null;
                        Land(plan);
                    }
                }
                catch (StorageException error)
                {
                    _plan = null;
                    _problem = error.Message;
                }
            }
        }
        finally
        {
            _setting = false;
        }
    }

    private void Land(PrintPlan plan)
    {
        _plan = plan;
        if (_fresh)
        {
            _fresh = false;
            _dealt++;
            _dealtAt = Now;
        }
    }

    protected override void Render()
    {
        using (Column(id: PagesId).FillWidth().MaxWidth(SheetWidth).AlignSelf(Align.Center).OnResize(FitCommand))
        {
            if (_plan is not { } plan)
            {
                if (_problem is not null)
                {
                    Text(_problem).Wrap();
                }

                return;
            }

            if (plan.ExportProblem is { } warning)
            {
                Text(warning).Wrap().Small();
            }

            // The last sheet is gone at once. The new one starts as a speck at the top of the desk and grows as it fades in.
            bool grown = _grown == _dealt;
            if (!grown)
            {
                At(_dealtAt + Beat, GrowCommand);
            }

            Container<Command> sheets = Column(id: "sheets", role: Role.Article, label: "Print preview").FillWidth().Gap(24)
                .TransformOrigin(0.5f, 0).Scale(grown ? 1 : 0).Opacity(grown ? 1 : 0);
            using (grown ? sheets.PaintSpring(Colors.Spring) : sheets.Snap())
            {
                foreach ((int number, PrintPage page) in plan.Pages.Index())
                {
                    Sheet(plan, page, number);
                }
            }
        }
    }

    private void Sheet(PrintPlan plan, PrintPage page, int number)
    {
        float scale = _width / plan.Width;
        using (Column(id: number, role: Role.Group, label: $"Page {number + 1}").FillWidth().Height(plan.Height * scale)
            .KeepSize().Fill(ColorF.White).Radius(2).Shadow(Colors.App<Shades>().PaperShadow).Clip())
        {
            for (int i = 0; i < page.Blocks.Count; i++)
            {
                PrintBlock block = page.Blocks[i];
                Box(role: Role.Decoration).Id(i).Absolute(block.X * scale, block.Y * scale)
                    .Size(block.Width * scale, block.Height * scale).Fill(ColorF.FromRgb(block.Color));
            }

            for (int i = 0; i < page.Texts.Count; i++)
            {
                Words(page.Texts[i], scale, plan.Width).Id(page.Blocks.Count + i);
            }
        }
    }

    private Element<Command> Words(PrintText text, float scale, float paper)
    {
        // Another text engine set the line, and another face stands in where ours is missing, so there is room to spare
        // and the words are held by the side that has to be exact. It never runs off the paper.
        float slack = Math.Min(4 + (text.Width * 0.12f), Math.Min(text.X, paper - text.X - text.Width));
        float left = text.Anchor switch { Alignment.Center => slack / 2, Alignment.Right => slack, _ => 0 };
        return Text(text.Text).Font(Faces.Print(text.Face)).FontSize(text.Size * scale / CurrentUi.TextScale)
            .TextColor(ColorF.FromRgb(text.Color))
            .Absolute((text.X - left) * scale, (text.Baseline - (Faces.Ascent(text.Face) * text.Size)) * scale)
            .Width((text.Width + slack) * scale)
            .TextAlign(text.Anchor switch
            {
                Alignment.Center => TextAlign.Center,
                Alignment.Right => TextAlign.End,
                _ => TextAlign.Start,
            });
    }

    [Command]
    private void Grow() => _grown = _dealt;

    [Command]
    private void Fit() => _width = LaidOutBoundsOf(PagesId).Width;
}
