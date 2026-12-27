using CvCare.Application.Ai;
using CvCare.Domain.Evidence;
using CvCare.Domain.Grounding;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Tailoring.Stages;

/// <summary>A role written for the job, what was refused on the way, and a note if the candidate's own words were
/// kept.</summary>
internal sealed record WrittenRole(CvRole Role, IReadOnlyList<RejectedClaim> Rejected, string? Note);

/// <summary>Stage 3, once a role: its bullet points. Each call sees one role's facts and no other's, and whatever goes
/// wrong, the role stays on the CV in the candidate's own words.</summary>
internal sealed class RoleWriter(StageRunner runner, ClaimGrounder grounder)
{
    public async Task<WrittenRole> WriteAsync(
        Role role, IReadOnlyList<RequirementMatch> matches, ClaimChecker checker, CancellationToken cancellation)
    {
        if (role.Achievements.Count == 0)
        {
            return new WrittenRole(CvRole.Of(role, []), [], null);
        }

        Fact[] citable =
        [
            new RoleFact(role), .. role.Achievements.Select(achievement => new AchievementFact(achievement, role)),
        ];
        PromptInput input = new PromptInput().Facts(citable).Matches(matches);
        return await runner.RunAsync(Stage.WriteRole, input, cancellation) switch
        {
            StageOutput<ClaimsAnswer>(var answer) => FromClaims(role, await grounder.GroundAsync(
                answer.Claims, citable, claim => checker.Check(claim, role), cancellation)),
            AiFailure failure => new WrittenRole(
                CvRole.Of(role, role.Achievements.Select(CvLine.Of)),
                [],
                $"{role.Title} at {role.Employer} is in your own words: {failure.Message}"),
        };
    }

    private static WrittenRole FromClaims(Role role, GroundedClaims grounded) => new(
        CvRole.Of(role, WithOriginals(role, grounded)), [.. grounded.Rejected.Select(rejected => rejected.Why)], null);

    // Where a claim was refused, what it was about goes in as the candidate wrote it, unless another line covers it.
    private static CvLine[] WithOriginals(Role role, GroundedClaims grounded)
    {
        HashSet<string> covered = [.. grounded.Lines.SelectMany(line => line.Evidence).Select(cited => cited.Id.Value)];
        IEnumerable<Achievement> dropped = role.Achievements.Where(achievement =>
            !covered.Contains(achievement.Id.Value)
            && grounded.Rejected.Any(rejected => rejected.Claim.FactIds.Contains(achievement.Id)));
        CvLine[] lines = [.. grounded.Lines, .. dropped.Select(CvLine.Of)];
        return lines.Length > 0 ? lines : [.. role.Achievements.Select(CvLine.Of)];
    }
}
