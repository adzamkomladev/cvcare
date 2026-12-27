using CvCare.Desktop.Look;

namespace CvCare.Desktop.Components;

/// <summary>What every page of the app is built from, so that they line up and read alike.</summary>
public abstract class SectionPage : Page
{
    /// <summary>The window's width below which what sits side by side goes one over the other.</summary>
    protected internal const float Stacked = 940;

    /// <summary>As wide as a page's words and fields go.</summary>
    protected const float PageWidth = 960;

    /// <summary>What a title keeps for itself before the buttons beside it go to a line of their own.</summary>
    private const float TitleWidth = 180;
    private const float AsideWidth = 210;
    private const double CopiedFor = 1.6;

    private double _copiedUntil;

    /// <summary>The room at the sides of a page.</summary>
    protected float Side => SideOf(Below(Stacked));

    internal static float SideOf(bool stacked) => stacked ? 20 : 36;

    /// <summary>Whether the page needs the whole width, as one with a CV beside it does. Any other keeps to the middle
    /// of a wide window.</summary>
    protected virtual bool Wide => false;

    /// <summary>The top of a page: what it is, what it's for, and in its using, what can be done. With a way back
    /// when it was opened from another.</summary>
    protected Opened Header(string title, string about, Command? back = null)
    {
        Container<Command> header = Centred(Row(id: "header").Gap(12).ItemsCenter().WrapItems())
            .PadTop(22).PadBottom(16);
        if (back is { } leave)
        {
            Button(Icons.Back, leave, ButtonKind.Ghost, label: "Back").Tooltip("Back");
        }

        using (Column().Grow().MinWidth(TitleWidth).Gap(2))
        {
            Text(title).AsTitle();
            if (about.Length > 0)
            {
                Text(about).Muted().Wrap().LineHeight(1.4f);
            }
        }

        // The buttons stay together: where there isn't the room, they all go under the title.
        return new Opened(header, Row(id: "actions").Gap(8).ItemsCenter());
    }

    /// <summary>What a page scrolls.</summary>
    protected Opened Body(string id, float gap = 20) => new(
        Column(id: id).Grow().PadTop(6).PadBottom(32).ScrollY().Scrollbars(), Centred(Column(id: "middle").Gap(gap)));

    protected Container<Command> Sheet(string id, float gap = 16) =>
        Column(id: id).FillWidth().Gap(gap).Pad(Below(620) ? 16 : 22)
            .Fill(Colors.Surface).Radius(Colors.CardRadius).Border(1, Colors.Border);

    protected void Rule() => Box(role: Role.Decoration).FillWidth().Height(1).Fill(Colors.Border);

    protected void Heading(VectorPath icon, string title, string? detail = null)
    {
        using (Row().Gap(12).ItemsCenter())
        {
            using (Row().Size(36).KeepSize().Center().Fill(Colors.App<Shades>().AccentSoft).Radius(10))
            {
                Icon(icon, role: Role.Decoration).Size(20).TextColor(Colors.AccentText);
            }

            using (Column().Share().Gap(3))
            {
                Text(title).AsHeading();
                if (detail is not null)
                {
                    Text(detail).Small().Muted().Wrap();
                }
            }
        }
    }

    /// <summary>The tabs of a page, in line with its title.</summary>
    protected Container<Command> Bar() => Centred(Row(id: "bar").Gap(12).ItemsCenter()).PadBottom(16);

    /// <summary>Holds a part of the page between its sides.</summary>
    protected Container<Command> Centred(Container<Command> part) =>
        part.PadX(Side).FillWidth().MaxWidth(Wide ? 0 : PageWidth + (2 * Side)).AlignSelf(Align.Center);

    /// <summary>A part of a page: what it is beside what goes in it, or over it where there isn't the room.</summary>
    protected Opened Panel(string title, ReadOnlySpan<char> about)
    {
        bool stacked = Below(Stacked);
        Container<Command> panel = Row(id: title, role: Role.Group, label: title).Gap(stacked ? 16 : 40)
            .Pad(stacked ? 16 : 24).Fill(Colors.Surface).Border(1, Colors.Border).Radius(Colors.CardRadius)
            .Direction(stacked ? Axis.Column : Axis.Row).FillWidth().MaxWidth(PageWidth);
        using (Column().Gap(4).Width(stacked ? null : AsideWidth).KeepSize())
        {
            Text(title).AsHeading();
            Text(about).Small().Muted().Wrap();
        }

        return new Opened(panel, Column().Gap(18).FillWidth(stacked).Share(!stacked));
    }

    /// <summary>The line that sums up something and folds it open. It takes the room it's given.</summary>
    protected void FoldHead(string title, string about, bool open, Command toggle)
    {
        using (Row(id: "fold", role: Role.Button, label: title).OnClick(toggle).Expanded(open).Grow()
            .Gap(12).ItemsCenter().PadX(12).PadY(10).Radius(Colors.Radius).HoverFill(Colors.Hover))
        {
            using (Column().Grow().Gap(1))
            {
                Text(title).Bold().Ellipsis();
                if (about.Length > 0)
                {
                    Text(about).Small().Muted().Ellipsis();
                }
            }

            Icon(Icons.ChevronDown, role: Role.Decoration).Size(16).Muted().Rotate(open ? 180 : 0);
        }
    }

    /// <summary>What a page or a part of it says while it has nothing to show. The way on goes in its using.</summary>
    protected Container<Command> Empty(VectorPath icon, string title, string about)
    {
        Container<Command> empty = Column(id: title).Gap(12).PadX(24).PadY(56).ItemsCenter().FillWidth().MaxWidth(PageWidth);
        using (Row().Size(56).KeepSize().JustifyCenter().ItemsCenter().Radius(28).Fill(Colors.App<Shades>().AccentSoft))
        {
            Icon(icon, role: Role.Decoration).Size(24).TextColor(Colors.AccentText);
        }

        Text(title).AsHeading().TextAlign(TextAlign.Center);
        Text(about).Muted().Wrap().TextAlign(TextAlign.Center).MaxWidth(420);
        return empty;
    }

    /// <summary>Copies the CV, and says so on itself for a moment.</summary>
    protected void CopyButton(Command copy)
    {
        bool copied = Now < _copiedUntil;
        if (copied)
        {
            RenderAt(_copiedUntil);
        }

        Button(copied ? Icons.Check : Icons.Copy, copied ? "Copied" : "Copy", copy, label: copied ? "Copied" : "Copy as Markdown");
    }

    protected void Copy(string markdown)
    {
        SetClipboard(markdown);
        _copiedUntil = Now + CopiedFor;
    }

    /// <summary>A container that is open together with the one it is in, closed as one.</summary>
    protected readonly struct Opened(Container<Command> outer, Container<Command> inner) : IDisposable
    {
        public void Dispose()
        {
            inner.Dispose();
            outer.Dispose();
        }
    }
}
