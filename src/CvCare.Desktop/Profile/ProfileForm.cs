using CvCare.Domain.Common;
using CvCare.Domain.Profiles;
using Role = CvCare.Domain.Profiles.Role;

namespace CvCare.Desktop.Profile;

/// <summary>The profile as it is being typed.</summary>
internal sealed class ProfileForm(CareerProfile saved)
{
    public TextEditor FullName { get; } = new() { Value = saved.Contact.FullName };

    public TextEditor Email { get; } = new() { Value = saved.Contact.Email };

    public TextEditor Phone { get; } = new() { Value = saved.Contact.Phone };

    public TextEditor Location { get; } = new() { Value = saved.Contact.Location };

    public TextEditor Website { get; } = new() { Value = saved.Contact.Website };

    public TextEditor Headline { get; } = new() { Value = saved.Headline };

    public TextEditor Summary { get; } = new() { Multiline = true, Value = saved.Summary };

    /// <summary>Skills, one a line.</summary>
    public TextEditor Skills { get; } = new()
    {
        Multiline = true,
        Value = string.Join('\n', saved.Skills.Select(skill => skill.Name)),
    };

    public List<RoleForm> Roles { get; } = [.. saved.Roles.Select(role => new RoleForm(role))];

    public List<EducationForm> Education { get; } = [.. saved.Education.Select(entry => new EducationForm(entry))];

    public List<SectionForm> Sections { get; } = [.. saved.Sections.Select(section => new SectionForm(section))];

    public string? NameError { get; private set; }

    /// <summary>The first entry that <see cref="Read"/> found something wrong in.</summary>
    public object? Mistaken =>
        NameError is not null ? null
        : Roles.Find(role => role.HasError)
        ?? Education.Find(entry => entry.HasError)
        ?? (object?)Sections.Find(section => section.Error is not null);

    public void Remove(object entry)
    {
        Roles.RemoveAll(role => role == entry);
        Education.RemoveAll(education => education == entry);
        Sections.RemoveAll(section => section == entry);
    }

    /// <summary>The profile, or null with the errors set on what is wrong.</summary>
    public CareerProfile? Read()
    {
        NameError = FormText.Required(FullName, "Enter your name");
        Role?[] roles = [.. Roles.Select(form => form.Read())];
        Education?[] education = [.. Education.Select(form => form.Read())];
        ProfileSection?[] sections = [.. Sections.Select(form => form.Read())];
        if (NameError is not null || roles.Contains(null) || education.Contains(null) || sections.Contains(null))
        {
            return null;
        }

        ContactDetails contact = new(
            FormText.Of(FullName),
            FormText.Of(Email),
            FormText.Of(Phone),
            FormText.Of(Location),
            FormText.Of(Website));
        return new CareerProfile(
            contact,
            FormText.Of(Headline),
            FormText.Of(Summary),
            [.. roles.OfType<Role>()],
            [.. education.OfType<Education>()],
            ReadSkills())
        { Sections = [.. sections.OfType<ProfileSection>()] };
    }

    // A skill keeps its id for as long as it keeps its name.
    private Skill[] ReadSkills() =>
    [
        .. FormText.Lines(Skills).Distinct(StringComparer.OrdinalIgnoreCase).Select(name =>
            saved.Skills.FirstOrDefault(skill => skill.Name == name) ?? new Skill(FactId.New(), name)),
    ];
}
