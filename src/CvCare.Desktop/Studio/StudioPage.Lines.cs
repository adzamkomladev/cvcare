using CvCare.Desktop.Look;
using CvCare.Domain.Evidence;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Studio;

/// <summary>The words of the CV, written straight on the outline, with no box round them until they are edited.</summary>
public sealed partial class StudioPage
{
    private int? _traced;

    private void Line(LineForm line, bool visible)
    {
        Paragraph paragraph = line.Read();
        bool shown = visible && line.Visible;
        if (paragraph.Kind is Ink.Bullet)
        {
            Text("•").Role(Role.Decoration).Muted().PadY(6);
        }

        CvLine? reworded = paragraph.Source is { Origin: LineOrigin.Tailored } source ? source : null;
        using (Column(id: "words").Share())
        {
            Words(line, paragraph.Kind, shown);
            if (reworded is not null && _traced == line.Key)
            {
                foreach (Citation citation in reworded.Evidence)
                {
                    Text($"Reworded from: {citation.Text}").Id(citation.Id.Value).Small().Muted().Wrap().PadBottom(6);
                }
            }
        }

        if (reworded is not null)
        {
            Button(Symbols.Sparkle, TraceCommand(line.Key), ButtonKind.Ghost, label: $"Where \"{paragraph.Text}\" comes from")
                .Tooltip("Reworded by AI. See your own words.");
        }
    }

    private void Words(LineForm line, Ink kind, bool shown)
    {
        string label = kind switch
        {
            Ink.Body => "Summary text",
            Ink.Title => "Title",
            Ink.Detail => "Details",
            _ => "Point",
        };
        TextField(line.Editor, label: label).OnChange(TypedCommand).Bare().PadY(6).FillWidth()
            .Bold(kind is Ink.Title).Muted(!shown || kind is Ink.Detail);
    }

    private void Chip(SectionForm section, ItemForm item, int number)
    {
        LineForm line = item.Lines[0];
        using (Row(id: item.Key).ItemsCenter().PadStart(12).PadEnd(item.Visible ? 6 : 2).Radius(999).Fill(Colors.Well)
            .HoverFill(Colors.Hover))
        {
            TextField(line.Editor, label: "Skill").OnChange(TypedCommand).Bare().PadY(4)
                .Width(WidthOf(line.Editor.Value)).Muted(!item.Visible);

            // Over the end of the word, so that the skills stand as close as words do.
            Container<Command> tools = Row(id: "tools").KeepSize();
            using (item.Visible ? tools.Pin(Align.End, Align.Center).Fill(Colors.RaisedSurface).Radius(999).ShowOnHover() : tools)
            {
                if (number > 0 && item.Visible)
                {
                    Button(Icons.Back, MoveCommand(() => Swap(section.Items, number, number - 1)), ButtonKind.Ghost,
                        label: $"Move {line.Editor.Value} earlier").Tooltip("Move earlier");
                }

                Button(item.Visible ? Symbols.Eye : Symbols.EyeOff, ToggleCommand(item), ButtonKind.Ghost,
                        label: $"{(item.Visible ? "Hide" : "Show")} {line.Editor.Value}")
                    .Tooltip(item.Visible ? "Leave off the CV" : "Put back on the CV");
            }
        }
    }

    // About as wide as its words, so that the skills sit side by side like the words of a sentence.
    private static float WidthOf(string words) => Math.Clamp((words.Length * 8.5f) + 16, 48, 320);

    [Command]
    private void Trace(int key) => _traced = _traced == key ? null : key;
}
