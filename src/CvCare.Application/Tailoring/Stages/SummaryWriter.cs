using CvCare.Application.Ai;
using CvCare.Domain.Evidence;
using CvCare.Domain.Grounding;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Tailoring.Stages;

internal sealed record WrittenSummary(
    IReadOnlyList<CvLine> Lines, IReadOnlyList<RejectedClaim> Rejected, string? Note);

/// <summary>Stage 3, alongside the roles: the opening lines. Falls back to the summary the candidate wrote.</summary>
internal sealed class SummaryWriter(StageRunner runner, ClaimGrounder grounder)
{
    public async Task<WrittenSummary> WriteAsync(
        string ownSummary,
        FactBook facts,
        IReadOnlyList<RequirementMatch> matches,
        ClaimChecker checker,
        CancellationToken cancellation)
    {
        PromptInput input = new PromptInput().Facts(facts.All).Matches(matches).Section("own_summary", ownSummary);
        return await runner.RunAsync(Stage.WriteSummary, input, cancellation) switch
        {
            StageOutput<ClaimsAnswer>(var answer) => FromClaims(ownSummary, await grounder.GroundAsync(
                answer.Claims, facts.All, checker.Check, cancellation)),
            AiFailure failure =>
                new WrittenSummary(Own(ownSummary), [], $"The summary is your own: {failure.Message}"),
        };
    }

    private static WrittenSummary FromClaims(string ownSummary, GroundedClaims grounded) => new(
        grounded.Lines.Count > 0 ? grounded.Lines : Own(ownSummary),
        [.. grounded.Rejected.Select(rejected => rejected.Why)],
        null);

    private static CvLine[] Own(string summary) =>
        string.IsNullOrWhiteSpace(summary) ? [] : [new CvLine(summary.Trim(), LineOrigin.Original, [])];
}
