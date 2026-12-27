using CvCare.Domain.Common;
using CvCare.Domain.Evidence;
using CvCare.Domain.Grounding;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Tailoring.Stages;

/// <summary>What became of a set of claims: the lines that passed, and those that didn't with the claim behind
/// each.</summary>
internal sealed record GroundedClaims(IReadOnlyList<CvLine> Lines, IReadOnlyList<(Claim Claim, RejectedClaim Why)> Rejected);

/// <summary>Lets a claim onto the CV only once the checker passes it. One that fails goes back to the model once,
/// with the checker's reasons, and is dropped if it fails again.</summary>
internal sealed class ClaimGrounder(StageRunner runner)
{
    public async Task<GroundedClaims> GroundAsync(
        IReadOnlyList<ClaimAnswer> answers,
        IReadOnlyList<Fact> citable,
        Func<Claim, ClaimVerdict> check,
        CancellationToken cancellation)
    {
        Claim[] claims = [.. answers.Select(answer => ToClaim(answer.Text, answer.FactIds)).Where(HasText)];
        ClaimVerdict[] verdicts = [.. claims.Select(check)];
        if (verdicts.Any(verdict => verdict is Unsupported))
        {
            await RepairAsync(claims, verdicts, citable, check, cancellation);
        }

        List<CvLine> lines = [with(capacity: claims.Length)];
        List<(Claim, RejectedClaim)> rejected = [];
        foreach ((Claim claim, ClaimVerdict verdict) in claims.Zip(verdicts))
        {
            switch (verdict)
            {
                case Supported:
                    IEnumerable<Fact> cited = citable.Where(fact => claim.FactIds.Contains(fact.Id));
                    lines.Add(new CvLine(claim.Text, LineOrigin.Tailored, [.. cited.Select(Citation.Of)]));
                    break;
                case Unsupported(var issues):
                    rejected.Add((claim, new RejectedClaim(claim.Text, [.. issues.Select(issue => issue.Describe())])));
                    break;
            }
        }

        return new GroundedClaims(lines, rejected);
    }

    // Puts each claim that comes back mended in the place of the one that failed. If the model can't be reached the
    // first verdicts stand: a repair can only ever add a line that passes.
    private async Task RepairAsync(
        Claim[] claims,
        ClaimVerdict[] verdicts,
        IReadOnlyList<Fact> citable,
        Func<Claim, ClaimVerdict> check,
        CancellationToken cancellation)
    {
        IEnumerable<string> failed = verdicts.Index()
            .Where(entry => entry.Item is Unsupported)
            .Select(entry => Describe(entry.Index + 1, claims[entry.Index], entry.Item));
        PromptInput input = new PromptInput().Facts(citable).Section("claims", failed);
        if (await runner.RunAsync(Stage.RepairClaims, input, cancellation)
            is not StageOutput<RepairAnswer>(var answer))
        {
            return;
        }

        foreach (RepairedClaim repaired in answer.Claims)
        {
            int index = repaired.Number - 1;
            if (index < 0 || index >= claims.Length || verdicts[index] is not Unsupported)
            {
                continue;
            }

            Claim mended = ToClaim(repaired.Text, repaired.FactIds);
            if (HasText(mended) && check(mended) is Supported passed)
            {
                claims[index] = mended;
                verdicts[index] = passed;
            }
        }
    }

    private static string Describe(int number, Claim claim, ClaimVerdict verdict)
    {
        IEnumerable<string> problems = verdict is Unsupported(var issues)
            ? issues.Select(issue => $"   - {issue.Describe()}")
            : [];
        return $"{number}. {claim.Text} (cites: {string.Join(", ", claim.FactIds)})\n{string.Join('\n', problems)}";
    }

    private static Claim ToClaim(string text, IEnumerable<string> factIds) => new(
        PromptInput.OneLine(text).TrimStart('-', '•', '*', ' '),
        [.. factIds.Select(id => FactId.From(id.Trim('[', ']', ' '))).Distinct()]);

    private static bool HasText(Claim claim) => claim.Text.Length > 0;
}
