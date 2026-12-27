namespace CvCare.Domain.Tailoring;

/// <summary>A separate, editable edition. The profile and the checked snapshot stay intact.</summary>
public sealed record CvDocument(
    IReadOnlyList<Paragraph> Header, IReadOnlyList<PaperSection> Sections, PaperStyle Style);

public sealed record PaperSection(string Title, bool Sidebar, IReadOnlyList<PaperItem> Items, bool Visible = true);

public sealed record PaperItem(IReadOnlyList<Paragraph> Lines, bool Visible = true);

public enum Ink { Name, Headline, Contact, Heading, Title, Detail, Body, Bullet, Skill }

public sealed record Paragraph(Ink Kind, string Text, bool Visible = true, CvLine? Source = null)
{
    public Paragraph Edit(string text) => text == Text ? this : this with { Text = text, Source = null };

    public bool Printed => Visible && !string.IsNullOrWhiteSpace(Text);
}
