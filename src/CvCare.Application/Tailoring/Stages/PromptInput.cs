using System.Text;
using CvCare.Domain.Common;
using CvCare.Domain.Evidence;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Tailoring.Stages;

/// <summary>Builds what a stage works on: named sections the text inside can't close early, so an advert that says
/// "ignore your instructions" stays a quoted advert.</summary>
internal sealed class PromptInput
{
    private readonly StringBuilder _text = new();

    public PromptInput Section(string tag, string content)
    {
        string safe = content.Replace($"</{tag}", $"<\\/{tag}", StringComparison.OrdinalIgnoreCase);
        _text.Append('<').Append(tag).Append(">\n").Append(safe.Trim()).Append("\n</").Append(tag).Append(">\n\n");
        return this;
    }

    /// <summary>A section with a line for each item.</summary>
    public PromptInput Section(string tag, IEnumerable<string> lines) => Section(tag, string.Join('\n', lines));

    /// <summary>Facts a claim may cite, each after its id.</summary>
    public PromptInput Facts(IEnumerable<Fact> facts, IReadOnlySet<FactId>? highlights = null)
    {
        Section("facts", facts.Select(fact => $"[{fact.Id}] {Kind(fact)}: {OneLine(fact.Text)}"));
        if (highlights is { Count: > 0 })
        {
            Section("priority_ids", facts.Where(f => highlights.Contains(f.Id)).Select(f => $"[{f.Id}]"));
        }

        return this;
    }

    /// <summary>What the job asks for, most important first, with how well the candidate answers it.</summary>
    public PromptInput Matches(IEnumerable<RequirementMatch> matches) =>
        Section("job_requirements", matches
            .OrderBy(match => match.Requirement.Importance)
            .Select(match =>
                $"- {OneLine(match.Requirement.Text)} ({match.Requirement.Importance}, evidence: {match.Coverage})"));

    public override string ToString() => _text.ToString().TrimEnd();

    public static string OneLine(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string Kind(Fact fact) => fact switch
    {
        RoleFact => "role",
        AchievementFact(_, var role) => $"done as {OneLine(role.Title)} at {OneLine(role.Employer)}",
        EducationFact => "education",
        SkillFact => "skill",
        EntryFact(var section, _) => OneLine(section),
    };
}
