using CvCare.Desktop.Look;

namespace CvCare.Desktop.Components;

/// <summary>What every page of the app is built from, so that they line up and read alike.</summary>
public abstract class SectionPage : Page
{
    /// <summary>The window's width below which what sits side by side goes one over the other.</summary>
    protected const float Stacked = 940;

    /// <summary>The bar across the top of a page: what it is, what it's for, and in its using, what can be done.</summary>
    protected Container<Command> Header(string title, string about)
    {
        Container<Command> header = HeaderBar();
        using (Column().Grow().MinWidth(TitleWidth).Gap(3))
        {
            Text(title).AsTitle();
            Text(about).Muted().Wrap();
        }

        return header;
    }

    /// <summary>The same bar, empty, for a page that puts something of its own at its start.</summary>
    protected Container<Command> HeaderBar() =>
        Row(id: "header").Gap(12).ItemsCenter().WrapItems().PadX(Side).PadY(20).BorderBottom(1, Colors.Border);

    /// <summary>What a page scrolls: its cards, no wider than reads well.</summary>
    protected Container<Command> Body(string id) =>
        Column(id: id).Grow().Gap(20).PadX(Side).PadY(24).ScrollY().Scrollbars();

    /// <summary>A card with a heading and, under it, what goes there.</summary>
    protected Container<Command> Panel(string title, ReadOnlySpan<char> about, VectorPath? icon = null)
    {
        Container<Command> panel = Card(Axis.Column, id: title).AsPanel().MaxWidth(PageWidth);
        using (Row().Gap(12).ItemsStart())
        {
            if (icon is not null)
            {
                IconTile(icon);
            }

            using (Column().Grow().Gap(2))
            {
                Text(title).AsHeading();
                Text(about).Small().Muted().Wrap();
            }
        }

        return panel;
    }

    /// <summary>What a page or a part of it says while it has nothing to show. The way on goes in its using.</summary>
    protected Container<Command> Empty(VectorPath icon, string title, string about)
    {
        Container<Command> empty = Column(id: title).Gap(12).PadX(24).PadY(40).ItemsCenter()
            .Fill(Colors.App<Shades>().Quiet).Border(1, Colors.Border).Radius(Colors.CardRadius);
        IconTile(icon);
        Text(title).AsHeading().TextAlign(TextAlign.Center);
        Text(about).Muted().Wrap().TextAlign(TextAlign.Center).MaxWidth(440);
        return empty;
    }

    protected const float PageWidth = 880;

    /// <summary>What a title keeps for itself before the buttons beside it go to a line of their own.</summary>
    protected const float TitleWidth = 180;

    private float Side => Below(Stacked) ? 20 : 32;

    private void IconTile(VectorPath icon)
    {
        using (Row().Size(36).KeepSize().JustifyCenter().ItemsCenter().Radius(10).Fill(Colors.App<Shades>().AccentSoft))
        {
            Icon(icon, role: Role.Decoration).Size(18).TextColor(Colors.AccentText);
        }
    }
}
