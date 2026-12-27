using CvCare.Desktop.Look;
using CvCare.Domain.Evidence;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Studio;

/// <summary>The part of the studio that says what is on the CV, in what words and in what order.</summary>
public sealed partial class StudioPage
{
    private int? _open;

    private void Entries()
    {
        using (Column(id: "header").Gap(12))
        {
            Heading(Symbols.Person, "CV header", "Edits here apply only to this draft.");
            foreach (LineForm line in _form.Header)
            {
                using (Column(id: line.Key))
                {
                    Line(line, line.Read().Kind.ToString());
                }
            }
        }

        using (Column(id: "sections").Gap(8))
        {
            Heading(Symbols.Layout, "Sections");
            foreach ((int index, SectionForm section) in _form.Sections.Index())
            {
                using (Column(id: section.Key).Radius(10).Border(1, Colors.Border).PadX(8).PadY(4))
                {
                    Section(section, index);
                }
            }
        }
    }

    private void Section(SectionForm section, int index)
    {
        bool open = _open == section.Key;
        using (Row(id: "head").ItemsCenter())
        {
            Switch("", section.Visible, ToggleCommand(section), label: $"Show {section.Title}");
            FoldHead(section.Title, "", open, FoldCommand(section.Key));
            Sort(_form.Sections, index, section.Title);
        }

        if (open)
        {
            using (Column(id: "items").Gap(20).PadTop(8).PadBottom(24))
            {
                if (_form.Style.Columns != Columns.Full)
                {
                    Checkbox("Place in sidebar", section.Sidebar, SidebarCommand(section));
                }

                foreach ((int number, ItemForm item) in section.Items.Index())
                {
                    using (Column(id: item.Key).Gap(8))
                    {
                        Item(section, item, number);
                    }
                }
            }
        }
    }

    private void Item(SectionForm section, ItemForm item, int number)
    {
        using (Row(id: "head").Gap(4).ItemsCenter())
        {
            Checkbox($"{section.Title} {number + 1}", item.Visible, ToggleCommand(item)).Bold().Grow();
            Sort(section.Items, number, section.Title);
        }

        if (!item.Visible)
        {
            return;
        }

        int first = item.Lines.FindIndex(line => line.Read().Kind == Ink.Bullet);
        foreach ((int index, LineForm line) in item.Lines.Index())
        {
            string label = line.Read().Kind switch
            {
                Ink.Body => "Summary text",
                Ink.Title => "Title",
                Ink.Detail => "Details",
                Ink.Skill => "Skill",
                _ => $"Bullet {index - first + 1}",
            };
            using (Column(id: line.Key))
            {
                Line(line, label, line.Read().Kind == Ink.Bullet ? () => Sort(item.Lines, index, label, first) : null);
            }
        }
    }

    private void Line(LineForm line, string label, Action? order = null)
    {
        Paragraph paragraph = line.Read();
        CvLine? reworded = paragraph.Source is { Origin: LineOrigin.Tailored } source ? source : null;
        using (Column(id: label).Gap(4))
        {
            using (Row().Gap(8).ItemsCenter())
            {
                if (paragraph.Kind is Ink.Bullet or Ink.Detail)
                {
                    Checkbox(label, line.Visible, ToggleCommand(line)).Grow();
                }
                else
                {
                    Text(label).Small().Bold().Grow();
                }

                if (reworded is not null)
                {
                    Badge("Reworded", NoticeKind.Info);
                }

                order?.Invoke();
            }

            if (!line.Visible)
            {
                return;
            }

            TextField(line.Editor, label: label).OnChange(TypedCommand).MinHeight(line.Editor.Multiline ? 70 : 36);
            foreach (Citation citation in reworded?.Evidence ?? [])
            {
                Text($"From: {citation.Text}").Id(citation.Id.Value).Small().Muted().Wrap();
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
    private void Fold(int key) => _open = _open == key ? null : key;

    [Command]
    private void Move(Action move)
    {
        move();
        Refresh();
    }

    [Command]
    private void Toggle(EntryForm entry)
    {
        entry.Visible = !entry.Visible;
        Refresh();
    }

    [Command]
    private void Sidebar(SectionForm section)
    {
        section.Sidebar = !section.Sidebar;
        Refresh();
    }
}
