using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Studio;

internal sealed class EditionForm(CvDocument original)
{
    public PaperStyle Style { get; set; } = original.Style;

    public List<LineForm> Header { get; } = [.. original.Header.Select(p => new LineForm(p))];

    public List<SectionForm> Sections { get; } = [.. original.Sections.Select(s => new SectionForm(s))];

    public void Reorder(IReadOnlyList<string> order)
    {
        List<string> titles = [.. order];
        SectionForm[] sorted = [.. Sections.OrderBy(s => titles.IndexOf(s.Title) switch
        {
            -1 => int.MaxValue,
            int index => index,
        })];
        Sections.Clear();
        Sections.AddRange(sorted);
    }

    public CvDocument Read() => new([.. Header.Select(line => line.Read())],
        [.. Sections.Select(section => section.Read())], Style);
}

internal sealed class SectionForm(PaperSection section)
{
    public bool Visible { get; set; } = section.Visible;
    public bool Sidebar { get; set; } = section.Sidebar;
    public string Title => section.Title;
    public List<ItemForm> Items { get; } = [.. section.Items.Select(item => new ItemForm(item))];
    public PaperSection Read() => new(Title, Sidebar, [.. Items.Select(item => item.Read())], Visible);
}

internal sealed class ItemForm(PaperItem item)
{
    public bool Visible { get; set; } = item.Visible;
    public List<LineForm> Lines { get; } = [.. item.Lines.Select(line => new LineForm(line))];
    public PaperItem Read() => new([.. Lines.Select(line => line.Read())], Visible);
}

internal sealed class LineForm(Paragraph original)
{
    public TextEditor Editor { get; } = new()
    {
        Value = original.Text, Multiline = original.Kind is Ink.Body or Ink.Bullet,
    };

    public bool Visible { get; set; } = original.Visible;
    public Paragraph Read() => original.Edit(Editor.Value) with { Visible = Visible };
}
