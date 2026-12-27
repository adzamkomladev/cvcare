using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Application.Tailoring;

/// <summary>Something the user says they did, and the role it was in. Only the user's words enter the profile. No
/// requirement, quote or model output is copied.</summary>
public sealed record AdditionalEvidence(FactId? RoleId, string Text)
{
    private const string Other = "Additional experience";

    /// <summary>Adds the user's lines to the profile.</summary>
    /// <param name="earlier">What an earlier version of this addition put there, which this one takes the place of.</param>
    public EvidenceResult AddTo(CareerProfile profile, IReadOnlySet<FactId> earlier)
    {
        string[] lines = Text.ReplaceLineEndings("\n").Split('\n',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length == 0)
        {
            return new EvidenceProblem("Describe what you did before saving.");
        }

        if (RoleId is { } id && profile.Roles.All(role => role.Id != id))
        {
            return new EvidenceProblem("That role is no longer in your profile. Choose another role.");
        }

        Lines added = new(lines);
        profile = Remove(profile, earlier);
        return new EvidenceUpdate(RoleId is null ? AddOther(profile, added) : AddToRole(profile, added), added.All, added.New);
    }

    /// <summary>Takes back what an addition put in the profile.</summary>
    public static CareerProfile Remove(CareerProfile profile, IReadOnlySet<FactId> added) => added.Count == 0 ? profile : profile with
    {
        Roles =
        [
            .. profile.Roles.Select(role => role.Achievements.Any(a => added.Contains(a.Id))
                ? role with { Achievements = [.. role.Achievements.Where(a => !added.Contains(a.Id))] } : role),
        ],
        Sections =
        [
            .. profile.Sections
                .Select(section => section.Entries.Any(entry => added.Contains(entry.Id))
                    ? section with { Entries = [.. section.Entries.Where(entry => !added.Contains(entry.Id))] } : section)
                .Where(section => section.Entries.Count > 0 || !Same(section.Title, Other)),
        ],
    };

    private CareerProfile AddToRole(CareerProfile profile, Lines lines) => profile with
    {
        Roles =
        [
            .. profile.Roles.Select(role => role.Id == RoleId ? role with
            {
                Achievements = lines.Join(role.Achievements, a => a.Id, a => a.Text, (id, text) => new Achievement(id, text)),
            } : role),
        ],
    };

    private static CareerProfile AddOther(CareerProfile profile, Lines lines)
    {
        List<ProfileSection> sections = [.. profile.Sections];
        int index = sections.FindIndex(section => Same(section.Title, Other));
        if (index < 0)
        {
            index = sections.Count;
            sections.Add(new ProfileSection(Other, []));
        }

        sections[index] = sections[index] with
        {
            Entries = lines.Join(sections[index].Entries, e => e.Id, e => e.Text, (id, text) => new SectionEntry(id, text)),
        };
        return profile with { Sections = sections };
    }

    private static bool Same(string a, string b) => a.Trim().Equals(b, StringComparison.OrdinalIgnoreCase);

    // A line the profile already has is used as it is, and never counted as new.
    private sealed class Lines(string[] texts)
    {
        public HashSet<FactId> All { get; } = [];
        public HashSet<FactId> New { get; } = [];

        public List<T> Join<T>(
            IReadOnlyList<T> present, Func<T, FactId> idOf, Func<T, string> textOf, Func<FactId, string, T> make)
        {
            List<T> joined = [.. present];
            foreach (string text in texts)
            {
                int index = joined.FindIndex(item => Same(textOf(item), text));
                if (index < 0)
                {
                    index = joined.Count;
                    joined.Add(make(FactId.New(), text));
                    New.Add(idOf(joined[index]));
                }

                All.Add(idOf(joined[index]));
            }

            return joined;
        }
    }
}

public union EvidenceResult(EvidenceUpdate, EvidenceProblem);

/// <param name="Highlights">The facts the user's lines stand for, to be put first.</param>
/// <param name="Added">Those of them that weren't in the profile before.</param>
public sealed record EvidenceUpdate(CareerProfile Profile, IReadOnlySet<FactId> Highlights, IReadOnlySet<FactId> Added);

public sealed record EvidenceProblem(string Message);
