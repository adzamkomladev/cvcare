using CvCare.Desktop.Look;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Studio;

/// <summary>What is on the CV and in what order, laid out as an outline of the page. What can be done to a part shows
/// when it is pointed at.</summary>
public sealed partial class StudioPage
{
    private int? _open;

    private void Entries()
    {
        using (Column(id: "header").Gap(8))
        {
            foreach (LineForm line in _form.Header)
            {
                string label = line.Read().Kind.ToString();
                using (Row(id: line.Key).Gap(12).ItemsCenter())
                {
                    Text(label).Small().Muted().Width(64 * CurrentUi.TextScale).KeepSize();
                    TextField(line.Editor, label: label).OnChange(TypedCommand).MinHeight(36).Share();
                }
            }

            using (Row().Gap(12).ItemsCenter())
            {
                Text("Links").Small().Muted().Width(64 * CurrentUi.TextScale).KeepSize();
                SocialLinks(_form.Style);
            }
        }

        using (Column(id: "sections").Gap(2))
        {
            foreach ((int index, SectionForm section) in _form.Sections.Index())
            {
                using (Column(id: section.Key))
                {
                    Section(section, index);
                    Divider();
                }
            }
        }
    }

    private void Section(SectionForm section, int index)
    {
        bool open = _open == section.Key;
        using (Row(id: "head").ItemsCenter().Margin(new Edges(-10, 0)).Radius(Colors.Radius).HoverFill(Colors.Hover))
        {
            using (Row(id: "fold", role: Role.Button, label: section.Title).OnClick(FoldCommand(section.Key)).Expanded(open)
                .Share().Gap(10).ItemsCenter().PadX(10).PadY(11).Radius(Colors.Radius))
            {
                Icon(Icons.ChevronDown, role: Role.Decoration).Size(14).Muted().Rotate(open ? 0 : -90);
                Text(section.Title).Bold().Muted(!section.Visible).Ellipsis();
                Text($"{section.Items.Count}").Small().Muted();
            }

            Tools(section, _form.Sections, index, section.Title, across: Align.Center);
        }

        if (open)
        {
            Contents(section);
        }
    }

    private void Contents(SectionForm section)
    {
        bool chips = section.Items.TrueForAll(item => item.Lines is [var only] && only.Read().Kind is Ink.Skill);
        using (Column(id: "items").Gap(14).PadTop(6).PadBottom(20))
        {
            if (chips)
            {
                using (Row(id: "chips").Gap(8).WrapItems())
                {
                    foreach ((int number, ItemForm item) in section.Items.Index())
                    {
                        Chip(section, item, number);
                    }
                }
            }
            else
            {
                foreach ((int number, ItemForm item) in section.Items.Index())
                {
                    using (Column(id: item.Key).Gap(2))
                    {
                        Item(section, item, number);
                    }
                }
            }

            if (_form.Style.Columns != Columns.Full)
            {
                Button(section.Sidebar ? "Move to main column" : "Move to sidebar", SidebarCommand(section), ButtonKind.Link)
                    .AlignSelf(Align.Start);
            }
        }
    }

    private void Item(SectionForm section, ItemForm item, int number)
    {
        int first = item.Lines.FindIndex(line => line.Read().Kind == Ink.Bullet);
        foreach ((int index, LineForm line) in item.Lines.Index())
        {
            // The first line stands for the whole entry: what is done to it is done to all of it.
            string name = item.Lines[0].Editor.Value;
            using (Row(id: line.Key).Gap(8).ItemsStart().Margin(new Edges(-10, 0)).PadX(10).Radius(Colors.Radius)
                .HoverFill(Colors.Hover))
            {
                Line(line, item.Visible);
                if (index == 0 && !line.Visible)
                {
                    // Left off by itself, in a draft from before the first line stood for the entry.
                    Tools(line, item.Lines, index, name, item.Lines.Count);
                }
                else if (index == 0)
                {
                    Tools(item, section.Items, number, name);
                }
                else if (line.Read().Kind is Ink.Bullet)
                {
                    Tools(line, item.Lines, index, $"point {index - first + 1} of {name}", first);
                }
                else
                {
                    Tools(line, item.Lines, index, $"dates and place of {name}", item.Lines.Count);
                }
            }

            if (!item.Visible)
            {
                return;
            }
        }
    }

    /// <summary>What can be done to a part, out of the way until it is pointed at. What is hidden says so always.</summary>
    /// <param name="first">Where the parts begin that can change places with it.</param>
    /// <param name="across">Where they are on it: at the top of what may be many lines, in the middle of one.</param>
    private void Tools<T>(EntryForm entry, List<T> peers, int index, string name, int first = 0,
        Align across = Align.Start)
    {
        // Over the words rather than beside them, so that they have the whole width.
        Container<Command> tools = Row(id: "tools").KeepSize();
        if (entry.Visible)
        {
            tools = tools.Pin(Align.End, across).Fill(Colors.RaisedSurface).Radius(Colors.Radius).ShowOnHover();
        }

        using (tools)
        {
            if (peers.Count - first > 1)
            {
                Button(Symbols.Up, MoveCommand(() => Swap(peers, index, index - 1)), ButtonKind.Ghost, label: $"Move {name} up")
                    .Disabled(index == first).Tooltip("Move up");
                Button(Symbols.Down, MoveCommand(() => Swap(peers, index, index + 1)), ButtonKind.Ghost, label: $"Move {name} down")
                    .Disabled(index == peers.Count - 1).Tooltip("Move down");
            }

            Button(entry.Visible ? Symbols.Eye : Symbols.EyeOff, ToggleCommand(entry), ButtonKind.Ghost,
                    label: $"{(entry.Visible ? "Hide" : "Show")} {name}")
                .Tooltip(entry.Visible ? "Leave off the CV" : "Put back on the CV");
        }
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
