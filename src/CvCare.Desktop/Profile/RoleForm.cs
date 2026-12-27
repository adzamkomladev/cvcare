using CvCare.Domain.Common;
using CvCare.Domain.Profiles;
using Role = CvCare.Domain.Profiles.Role;

namespace CvCare.Desktop.Profile;

/// <summary>A role as it is being typed.</summary>
internal sealed class RoleForm(Role? saved = null)
{
    public FactId Id { get; } = saved?.Id ?? FactId.New();

    public TextEditor Title { get; } = new() { Value = saved?.Title ?? "" };

    public TextEditor Employer { get; } = new() { Value = saved?.Employer ?? "" };

    public TextEditor Location { get; } = new() { Value = saved?.Location ?? "" };

    public PeriodForm Period { get; } = new(saved?.Period);

    /// <summary>What was done, one thing a line.</summary>
    public TextEditor Achievements { get; } = new()
    {
        Multiline = true,
        Value = string.Join('\n', saved?.Achievements.Select(achievement => achievement.Text) ?? []),
    };

    public string? TitleError { get; private set; }

    public string? EmployerError { get; private set; }

    public bool HasError => (TitleError ?? EmployerError ?? Period.Error) is not null;

    /// <summary>The role, or null with the errors set.</summary>
    public Role? Read()
    {
        TitleError = FormText.Required(Title, "Enter the job title");
        EmployerError = FormText.Required(Employer, "Enter the employer");
        Period? period = Period.Read(required: true);
        return TitleError is null && EmployerError is null && period is { } read
            ? new Role(Id, FormText.Of(Title), FormText.Of(Employer), FormText.Of(Location), read, ReadAchievements())
            : null;
    }

    // A line that hasn't changed keeps its id, so that what cited it before still finds it.
    private Achievement[] ReadAchievements()
    {
        List<Achievement> before = [.. saved?.Achievements ?? []];
        return [.. FormText.Lines(Achievements).Select(line =>
        {
            Achievement? same = before.Find(achievement => achievement.Text == line);
            return same is not null && before.Remove(same) ? same : new Achievement(FactId.New(), line);
        })];
    }
}
