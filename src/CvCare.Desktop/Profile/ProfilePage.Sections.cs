using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Profile;

/// <summary>The part of the profile for what fits nowhere else: languages, projects, awards.</summary>
public sealed partial class ProfilePage
{
    private static readonly string[] Presets =
        ["Languages", "Projects", "Open Source", "Certifications", "Publications", "Volunteering", "Speaking", "Awards", "Custom"];

    private void Sections()
    {
        using (Panel("Add a section", "For whatever else belongs on your CV.", Symbols.Sheet))
        {
            using (Row().Gap(8).WrapItems())
            {
                foreach (string title in Presets)
                {
                    Button(Icons.Plus, title, AddSectionCommand(title), id: title);
                }
            }
        }

        foreach ((int i, SectionForm section) in _form.Sections.Index())
        {
            using (Card(Axis.Column, id: i).AsPanel().MaxWidth(PageWidth))
            {
                using (CardTitle(section.Title.Value, "New section", ""))
                {
                    Button(Symbols.Bin, RemoveSectionCommand(section), ButtonKind.Ghost, label: $"Remove section {section.Title.Value}")
                        .Tooltip("Remove this section");
                }

                using (Pair("title"))
                {
                    Input("Section title", section.Title, error: section.Error);
                }

                Lines("Entries", section.Entries, "One a line");
            }
        }
    }

    // What is wrong may be on a part that isn't open, so that one is opened.
    private Part PartToMend() =>
        _form.NameError is not null ? Part.About
        : _form.Roles.Exists(role => role.HasError) ? Part.Experience
        : _form.Sections.Exists(section => section.Error is not null) ? Part.More
        : Part.Education;

    [Command]
    private void AddSection(string title)
    {
        _form.Sections.Add(new SectionForm(new ProfileSection(title == "Custom" ? "" : title, [])));
        Edited();
    }

    [Command]
    private void RemoveSection(SectionForm section)
    {
        _form.Sections.Remove(section);
        Edited();
    }
}
