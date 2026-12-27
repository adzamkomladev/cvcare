using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Domain.Evidence;

/// <summary>A profile taken apart into facts that can be cited by id.</summary>
public sealed class FactBook
{
    private readonly Dictionary<FactId, Fact> _byId;

    private FactBook(IReadOnlyList<Fact> facts)
    {
        All = facts;
        _byId = facts.ToDictionary(fact => fact.Id);
    }

    /// <summary>Every fact, in the profile's order.</summary>
    public IReadOnlyList<Fact> All { get; }

    /// <summary>The fact with this id, or null: ids come from a model, so a miss is expected, not exceptional.</summary>
    public Fact? this[FactId id] => _byId.GetValueOrDefault(id);

    public static FactBook From(CareerProfile profile)
    {
        List<Fact> facts = [];
        foreach (Role role in profile.Roles)
        {
            facts.Add(new RoleFact(role));
            facts.AddRange(role.Achievements.Select(achievement => new AchievementFact(achievement, role)));
        }

        facts.AddRange(profile.Education.Select(education => new EducationFact(education)));
        facts.AddRange(profile.Skills.Select(skill => new SkillFact(skill)));
        facts.AddRange(profile.Sections.SelectMany(section =>
            section.Entries.Select(entry => new EntryFact(section.Title, entry))));
        return new FactBook(facts);
    }

    /// <summary>The facts these ids name, once each, leaving out ids that name nothing.</summary>
    public IReadOnlyList<Fact> Resolve(IEnumerable<FactId> ids) =>
        [.. ids.Distinct().Select(id => this[id]).OfType<Fact>()];
}
