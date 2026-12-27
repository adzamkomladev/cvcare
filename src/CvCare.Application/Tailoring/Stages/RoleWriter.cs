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
        PromptInput input = new PromptInput().Facts(citable, runner.Options.Highlights).Matches(matches);
        return await runner.RunAsync(Stage.WriteRole, input, cancellation) switch
        {
            StageOutput<ClaimsAnswer>(var answer) => FromClaims(role, await grounder.GroundAsync(
                answer.Claims, citable, claim => checker.CheckWriting(claim, role), cancellation)),
            AiFailure failure => new WrittenRole(
                CvRole.Of(role, role.Achievements.Select(CvLine.Of).OrderByDescending(Highlighted)),
                [],
                $"{role.Title} at {role.Employer} is in your own words: {failure.Message}"),
        };
    }

    private WrittenRole FromClaims(Role role, GroundedClaims grounded) => new(
        CvRole.Of(role, WithOriginals(role, grounded)), [.. grounded.Rejected.Select(rejected => rejected.Why)], null);

    // Where a claim was refused, what it was about goes in as the candidate wrote it, unless another line covers it.
    private CvLine[] WithOriginals(Role role, GroundedClaims grounded)
    {
        HashSet<string> covered = [.. grounded.Lines.SelectMany(line => line.Evidence).Select(cited => cited.Id.Value)];
        IEnumerable<Achievement> dropped = role.Achievements.Where(achievement =>
            !covered.Contains(achievement.Id.Value)
            && (runner.Options.Highlights.Contains(achievement.Id)
                || grounded.Rejected.Any(rejected => rejected.Claim.FactIds.Contains(achievement.Id))));
        CvLine[] lines = [.. grounded.Lines, .. dropped.Select(CvLine.Of)];
        if (lines.Length == 0 || (grounded.Lines.Count == 0 && grounded.Rejected.Count == 0))
        {
            return [.. role.Achievements.Select(CvLine.Of).OrderByDescending(Highlighted)];
        }

        // An explicit request to include a fact takes priority over the target number of bullets.
        int limit = Math.Max(runner.Options.BulletLimit, lines.Count(Highlighted));
        return [.. lines.OrderByDescending(Highlighted).Take(limit)];
    }

    private bool Highlighted(CvLine line) => line.Evidence.Any(c => runner.Options.Highlights.Contains(c.Id));
}
