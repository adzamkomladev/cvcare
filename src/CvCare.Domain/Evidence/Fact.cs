using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Domain.Evidence;

/// <summary>One citable statement from the profile. Closed: a new kind of fact must be handled everywhere facts are,
/// and the compiler finds the places.</summary>
public closed record Fact(FactId Id)
{
    /// <summary>The fact as a sentence: what the model reads, and what a claim is checked against.</summary>
    public abstract string Text { get; }
}

public sealed record RoleFact(Role Role) : Fact(Role.Id)
{
    public override string Text => $"{Role.Title} at {Role.Employer} ({Role.Period})";
}

public sealed record AchievementFact(Achievement Achievement, Role Role) : Fact(Achievement.Id)
{
    public override string Text => Achievement.Text;
}

public sealed record EducationFact(Education Education) : Fact(Education.Id)
{
    public override string Text => Education.Period is { } period
        ? $"{Education.Qualification}, {Education.Institution} ({period})"
        : $"{Education.Qualification}, {Education.Institution}";
}

public sealed record SkillFact(Skill Skill) : Fact(Skill.Id)
{
    public override string Text => Skill.Name;
}

public sealed record EntryFact(string Section, SectionEntry Entry) : Fact(Entry.Id)
{
    public override string Text => Entry.Text;
}

/// <summary>A fact as it stood when it was cited, so a saved CV still explains itself after the profile
/// changes.</summary>
public sealed record Citation(FactId Id, string Text)
{
    public static Citation Of(Fact fact) => new(fact.Id, fact.Text);
}
