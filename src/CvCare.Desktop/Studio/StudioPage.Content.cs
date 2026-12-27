using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Evidence;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Studio;

/// <summary>The part of the studio that says what is on the CV, in what words and in what order.</summary>
public sealed partial class StudioPage
{
    private void Entries()
    {
        Text("Changes here are to this CV alone. Your profile stays as it is.").Small().Muted().Wrap();
        using (Card(Axis.Column, id: "header").AsPanel().Gap(12))
        {
            Text("Top of the page").AsHeading();
            foreach ((int index, LineForm head) in _form.Header.Index())
            {
                using (Column(id: index))
                {
                    EditLine(head, head.Read().Kind.ToString());
                }
            }
        }

        foreach ((int index, SectionForm section) in _form.Sections.Index())
        {
            using (Card(Axis.Column, id: index).AsPanel().Gap(12))
            {
                using (Row().Gap(4).ItemsCenter())
                {
                    Checkbox(section.Title, section.Visible, ToggleSectionCommand(section)).Bold().Grow();
                    Sort(_form.Sections, index, section.Title);
                }

                if (section.Visible)
                {
                    Entries(section);
                }
            }
        }
    }

    private void Entries(SectionForm section)
    {
        if (_form.Style.Columns != Columns.Full)
        {
            Checkbox("Place in sidebar", section.Sidebar, SidebarCommand(section));
        }

        foreach ((int number, ItemForm item) in section.Items.Index())
        {
            using (Column(id: number).Gap(8).PadTop(12).Border(new Edges(Top: 1), Colors.Border))
            {
                using (Row().Gap(4).ItemsCenter())
                {
                    Checkbox($"{section.Title} {number + 1}", item.Visible, ToggleItemCommand(item)).Grow();
                    Sort(section.Items, number, section.Title);
                }

                if (item.Visible)
                {
                    Lines(item);
                }
            }
        }
    }

    private void Lines(ItemForm item)
    {
        int first = item.Lines.FindIndex(line => line.Read().Kind == Ink.Bullet);
        foreach ((int i, LineForm line) in item.Lines.Index())
        {
            Ink kind = line.Read().Kind;
            string label = kind switch
            {
                Ink.Body => "Summary text",
                Ink.Title => "Title",
                Ink.Detail => "Details",
                Ink.Skill => "Skill",
                _ => $"Bullet {i - first + 1}",
            };
            using (Column(id: i).Gap(4))
            {
                EditLine(line, label, kind == Ink.Bullet ? () => Sort(item.Lines, i, label, first) : null);
            }
        }
    }

    private void EditLine(LineForm line, string label, Action? order = null)
    {
        using (Column(id: label).Gap(4))
        {
            Paragraph p = line.Read();
            using (Row().Gap(8).ItemsCenter())
            {
                if (p.Kind is Ink.Bullet or Ink.Detail)
                {
                    Checkbox(label, line.Visible, ToggleLineCommand(line)).Grow();
                }
                else
                {
                    Text(label).Small().Bold().Grow();
                }

                if (p.Source is { Origin: LineOrigin.Tailored })
                {
                    Badge("Reworded", NoticeKind.Info);
                }

                order?.Invoke();
            }

            if (line.Visible)
            {
                TextField(line.Editor, label: label).OnChange(TypedCommand).MinHeight(line.Editor.Multiline ? 70 : 36);
                if (p.Source is { Origin: LineOrigin.Tailored } source)
                {
                    using (Column(id: "sources").Gap(4).PadStart(10).Border(new Edges(Start: 2), Colors.App<Shades>().AccentEdge))
                    {
                        foreach (Citation citation in source.Evidence)
                        {
                            Text(citation.Text).Id(citation.Id.Value).Small().Muted().Wrap();
                        }
                    }
                }
            }
        }
    }

    private void Sort<T>(List<T> values, int index, string title, int first = 0)
    {
        if (values.Count - first < 2)
        {
            return;
        }

        Button(Symbols.Up, MoveCommand(() => Swap(values, index, index - 1)), ButtonKind.Ghost, label: $"Move {title} up")
            .Disabled(index == first).Tooltip("Move up");
        Button(Symbols.Down, MoveCommand(() => Swap(values, index, index + 1)), ButtonKind.Ghost, label: $"Move {title} down")
            .Disabled(index == values.Count - 1).Tooltip("Move down");
    }

    private static void Swap<T>(List<T> values, int a, int b) => (values[a], values[b]) = (values[b], values[a]);

    [Command]
    private void Move(Action move)
    {
        move();
        Refresh();
    }

    [Command]
    private void ToggleSection(SectionForm section)
    {
        section.Visible = !section.Visible;
        Refresh();
    }

    [Command]
    private void Sidebar(SectionForm section)
    {
        section.Sidebar = !section.Sidebar;
        Refresh();
    }

    [Command]
    private void ToggleItem(ItemForm item)
    {
        item.Visible = !item.Visible;
        Refresh();
    }

    [Command]
    private void ToggleLine(LineForm line)
    {
        line.Visible = !line.Visible;
        Refresh();
    }
}
