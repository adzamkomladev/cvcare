using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Application.Tailoring;

/// <summary>Only the user's words enter the profile. No requirement, quote or model output is copied.</summary>
public sealed record AdditionalEvidence(FactId? RoleId, string Text)
{
    private const string Other = "Additional experience";

    public static EvidenceResult Apply(CareerProfile profile, IEnumerable<AdditionalEvidence> additions)
    {
        HashSet<FactId> highlights = [];
        foreach (AdditionalEvidence addition in additions)
        {
            string[] lines = addition.Text.ReplaceLineEndings("\n").Split('\n',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (lines.Length == 0)
            {
                return new EvidenceProblem("Describe what you did before saving.");
            }

            if (addition.RoleId is not { } id)
            {
                profile = AddOther(profile, lines, highlights);
                continue;
            }

            if (profile.Roles.FirstOrDefault(role => role.Id == id) is not { } role)
            {
                return new EvidenceProblem("That role is no longer in your profile. Choose another role.");
            }

            List<Achievement> achievements = [.. role.Achievements];
            foreach (string line in lines)
            {
                Achievement? item = achievements.Find(a => Same(a.Text, line));
                if (item is null)
                {
                    item = new Achievement(FactId.New(), line);
                    achievements.Add(item);
                }

                highlights.Add(item.Id);
            }

            Role updated = role with { Achievements = achievements };
            profile = profile with { Roles = [.. profile.Roles.Select(r => r.Id == id ? updated : r)] };
        }

        return new EvidenceUpdate(profile, highlights);
    }

    private static CareerProfile AddOther(CareerProfile profile, string[] lines, HashSet<FactId> highlights)
    {
        List<ProfileSection> sections = [.. profile.Sections];
        int index = sections.FindIndex(section => Same(section.Title, Other));
        if (index < 0)
        {
            index = sections.Count;
            sections.Add(new ProfileSection(Other, []));
        }

        List<SectionEntry> entries = [.. sections[index].Entries];
        foreach (string line in lines)
        {
            SectionEntry? item = entries.Find(entry => Same(entry.Text, line));
            if (item is null)
            {
                item = new SectionEntry(FactId.New(), line);
                entries.Add(item);
            }

            highlights.Add(item.Id);
        }

        sections[index] = sections[index] with { Entries = entries };
        return profile with { Sections = sections };
    }

    private static bool Same(string a, string b) => a.Trim().Equals(b, StringComparison.OrdinalIgnoreCase);
}

public union EvidenceResult(EvidenceUpdate, EvidenceProblem);
public sealed record EvidenceUpdate(CareerProfile Profile, IReadOnlySet<FactId> Highlights);
public sealed record EvidenceProblem(string Message);
