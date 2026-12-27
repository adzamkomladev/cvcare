using CvCare.Application.Ai;
using CvCare.Domain.Common;
using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Tailoring.Stages;

/// <summary>Stage 2: which facts answer which requirement? Every requirement gets an answer, and one with no real
/// fact behind it is a gap, whatever the model says.</summary>
internal sealed class EvidenceMatcher(StageRunner runner)
{
    public async Task<StageResult<IReadOnlyList<RequirementMatch>>> MatchAsync(
        JobBrief brief, FactBook facts, CancellationToken cancellation)
    {
        PromptInput input = new PromptInput()
            .Facts(facts.All)
            .Section("job_requirements", brief.Requirements.Select(requirement =>
                $"[{requirement.Id}] {requirement.Text} ({requirement.Importance})"));
        return await runner.RunAsync(Stage.MatchEvidence, input, cancellation) switch
        {
            StageOutput<MatchAnswer>(var answer) => new StageOutput<IReadOnlyList<RequirementMatch>>(
                ToMatches(brief.Requirements, facts, answer)),
            AiFailure failure => failure,
        };
    }

    private static RequirementMatch[] ToMatches(
        IReadOnlyList<Requirement> requirements, FactBook facts, MatchAnswer answer)
    {
        Dictionary<RequirementId, RequirementMatch> found = [];
        foreach (MatchedRequirement match in answer.Matches)
        {
            if (requirements[RequirementId.From(match.RequirementId)] is not { } requirement)
            {
                continue;
            }

            IReadOnlyList<Fact> evidence = match.Coverage is Coverage.None
                ? []
                : facts.Resolve(match.FactIds.Select(FactId.From));
            string[] names = [.. requirement.Names.Where(name => JobTerms.Contains(requirement.Quote, name))];
            if (names.Length > 0)
            {
                evidence = [.. evidence.Where(fact => names.Any(name => JobTerms.Contains(fact.Text, name)))];
            }
            else
            {
                evidence = [.. evidence.Where(fact => JobTerms.Overlaps(requirement.Quote, fact.Text))];
            }

            Coverage coverage = evidence.Count == 0 ? Coverage.None
                : names.Any(name => !evidence.Any(fact => JobTerms.Contains(fact.Text, name)))
                    ? Coverage.Partial : match.Coverage;
            found.TryAdd(
                requirement.Id, new RequirementMatch(requirement, coverage, [.. evidence.Select(Citation.Of)]));
        }

        return [.. requirements.Select(requirement =>
            found.GetValueOrDefault(requirement.Id) ?? new RequirementMatch(requirement, Coverage.None, []))];
    }
}
