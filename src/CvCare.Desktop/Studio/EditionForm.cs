using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Studio;

/// <summary>A CV as it is being arranged.</summary>
internal sealed class EditionForm(CvDocument original)
{
    public PaperStyle Style { get; set; } = original.Style;

    public List<LineForm> Header { get; } = [.. original.Header.Select(line => new LineForm(line))];

    public List<SectionForm> Sections { get; } = [.. original.Sections.Select(section => new SectionForm(section))];

    /// <summary>Puts the sections in the order their titles are given in, and any others after them.</summary>
    public void Reorder(IReadOnlyList<string> titles)
    {
        List<string> order = [.. titles];
        SectionForm[] sorted = [.. Sections.OrderBy(section => (uint)order.IndexOf(section.Title))];
        Sections.Clear();
        Sections.AddRange(sorted);
    }

    public CvDocument Read() => new(
        [.. Header.Select(line => line.Read())],
        [.. Sections.Select(section => section.Read())],
        Style);
}

/// <summary>Anything on the CV that can be left off it, and moved.</summary>
internal abstract class EntryForm(bool visible)
{
    private static int _last;

    /// <summary>Tells it from the others wherever it is moved to, so that it is seen to move.</summary>
    public int Key { get; } = Interlocked.Increment(ref _last);

    public bool Visible { get; set; } = visible;
}

internal sealed class SectionForm(PaperSection original) : EntryForm(original.Visible)
{
    public string Title => original.Title;

    public bool Sidebar { get; set; } = original.Sidebar;

    public List<ItemForm> Items { get; } = [.. original.Items.Select(item => new ItemForm(item))];

    public PaperSection Read() => new(Title, Sidebar, [.. Items.Select(item => item.Read())], Visible);
}

internal sealed class ItemForm(PaperItem original) : EntryForm(original.Visible)
{
    public List<LineForm> Lines { get; } = [.. original.Lines.Select(line => new LineForm(line))];

    public PaperItem Read() => new([.. Lines.Select(line => line.Read())], Visible);
}

internal sealed class LineForm(Paragraph original) : EntryForm(original.Visible)
{
    public TextEditor Editor { get; } = new()
    {
        Value = original.Text,
        Multiline = original.Kind is Ink.Body or Ink.Bullet,
    };

    public Paragraph Read() => original.Edit(Editor.Value) with { Visible = Visible };
}
