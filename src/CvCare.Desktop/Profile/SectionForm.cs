using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Profile;

/// <summary>A section of the user's own as it is being typed.</summary>
internal sealed class SectionForm(ProfileSection saved)
{
    /// <summary>Tells it from the others on the page. It isn't saved.</summary>
    public FactId Id { get; } = FactId.New();

    public TextEditor Title { get; } = new() { Value = saved.Title };

    /// <summary>What is in it, one thing a line.</summary>
    public TextEditor Entries { get; } = new()
    {
        Multiline = true,
        Value = string.Join('\n', saved.Entries.Select(entry => entry.Text)),
    };

    public string? Error { get; private set; }

    /// <summary>The section, or null with the error set.</summary>
    public ProfileSection? Read()
    {
        Error = FormText.Required(Title, "Enter a section title");
        List<SectionEntry> before = [.. saved.Entries];
        SectionEntry[] entries = [.. FormText.Lines(Entries).Select(line =>
        {
            SectionEntry? match = before.Find(entry => entry.Text == line);
            return match is not null && before.Remove(match) ? match : new SectionEntry(FactId.New(), line);
        })];
        return Error is null ? new ProfileSection(FormText.Of(Title), entries) : null;
    }
}
