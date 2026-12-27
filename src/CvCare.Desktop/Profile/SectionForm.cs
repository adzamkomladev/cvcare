using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Profile;

internal sealed class SectionForm(ProfileSection saved)
{
    public TextEditor Title { get; } = new() { Value = saved.Title };
    public TextEditor Entries { get; } = new()
    {
        Multiline = true, Value = string.Join('\n', saved.Entries.Select(entry => entry.Text)),
    };
    public string? Error { get; private set; }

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
