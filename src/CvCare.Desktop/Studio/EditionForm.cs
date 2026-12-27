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

internal sealed class LineForm : EntryForm
{
    private readonly Paragraph _original;

    public LineForm(Paragraph original) : base(original.Visible)
    {
        _original = original;
        Editor = new TextEditor
        {
            Value = original.Text,
            Multiline = original.Kind is not (Ink.Name or Ink.Headline or Ink.Skill),
            EnterSends = !Long,
        };

        // A long line shows its beginning, not its end.
        Editor.MoveTo(0);
    }

    public TextEditor Editor { get; }

    private bool Long => _original.Kind is Ink.Body or Ink.Bullet;

    // A title may wrap in its field, but is one line on the CV.
    private string Typed => Long ? Editor.Value : Editor.Value.ReplaceLineEndings(" ");

    public Paragraph Read() => _original.Edit(Typed) with { Visible = Visible };
}
