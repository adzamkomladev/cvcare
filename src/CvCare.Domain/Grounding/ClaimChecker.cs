using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;

namespace CvCare.Domain.Grounding;

/// <summary>
/// Decides, without a model, whether a claim stands on the facts it cites. A claim is refused when it cites nothing,
/// cites what isn't there or was done in another role, or holds a number, a name or a degree of responsibility that
/// its evidence doesn't.
/// </summary>
/// <remarks>
/// It checks what can be checked mechanically. A paraphrase that shifts the meaning using ordinary words can pass,
/// which is why each line also keeps its citations for the user to read. So can a name that only starts a sentence, if
/// it is written like any other word and the advert doesn't mention it.
/// </remarks>
public sealed class ClaimChecker(FactBook facts, IReadOnlyList<Requirement> requirements)
{
    // Saying you led what you helped with is the commonest way a CV stretches the truth.
    private static readonly HashSet<string> OwnershipClaims =
    [
        with(StringComparer.Ordinal),
        "led", "lead", "drove", "managed", "owned", "directed", "headed", "spearheaded", "architected", "founded", "oversaw",
    ];

    private static readonly HashSet<string> OwnershipEvidence =
    [
        with(StringComparer.Ordinal),
        .. OwnershipClaims,
        "leading", "driving", "manage", "manager", "managing", "own", "owner", "owning", "head", "director", "directing",
        "architect", "founder", "oversee", "overseeing",
    ];

    private static readonly HashSet<string> SeniorityClaims =
        [with(StringComparer.Ordinal), "senior", "principal", "chief", "expert"];

    // What the advert names. A model eager to please copies these into the CV, in any case and any position.
    private readonly HashSet<string> _advertTerms =
    [
        with(StringComparer.Ordinal),
        .. requirements
            .SelectMany(requirement =>
                Terms.Named(requirement.Quote).Concat(requirement.Names.SelectMany(Terms.OfName)))
            .Select(Terms.Normalize),
    ];

    /// <summary>Checks a claim about the candidate as a whole.</summary>
    public ClaimVerdict Check(Claim claim) => Check(claim, scope: null);

    /// <summary>Checks a claim made under one role: it may cite only that role and what was done in it.</summary>
    public ClaimVerdict Check(Claim claim, Role? scope)
    {
        IReadOnlyList<Fact> cited = facts.Resolve(claim.FactIds);
        List<ClaimIssue> issues =
        [
            .. claim.FactIds.Where(id => facts[id] is null).Select(id => new UnknownFact(id)),
        ];
        if (claim.FactIds.Count == 0)
        {
            issues.Add(new NoEvidence());
        }

        if (scope is not null)
        {
            issues.AddRange(cited
                .Where(fact => !BelongsTo(fact, scope))
                .Select(fact => new EvidenceFromElsewhere(fact.Text)));
        }

        // The role a line stands under is on the page above it, so its own words count as evidence too.
        string evidence = string.Join('\n', cited.SelectMany(EvidenceOf).Concat(scope is null ? [] : EvidenceOf(new RoleFact(scope))));
        issues.AddRange(UnsupportedWording(claim.Text, evidence));
        return issues.Count == 0 ? new Supported() : new Unsupported(issues);
    }

    private IEnumerable<ClaimIssue> UnsupportedWording(string claim, string evidence)
    {
        HashSet<string> numbers = [.. Quantities.In(evidence).Select(number => number.Value)];
        foreach ((string written, string value) in Quantities.In(claim).DistinctBy(number => number.Value))
        {
            if (!numbers.Contains(value))
            {
                yield return new UnsupportedNumber(written);
            }
        }

        HashSet<string> evidenceWords = Terms.Words(evidence);
        IEnumerable<string> names = Terms.Named(claim)
            .Concat(Terms.Written(claim).Where(word => _advertTerms.Contains(Terms.Normalize(word))))
            .DistinctBy(Terms.Normalize);
        foreach (string name in names)
        {
            if (!evidenceWords.Contains(Terms.Normalize(name)))
            {
                yield return new UnsupportedTerm(name);
            }
        }

        string? ownership = Terms.Written(claim).FirstOrDefault(word => OwnershipClaims.Contains(Terms.Normalize(word)));
        if (ownership is not null && !evidenceWords.Overlaps(OwnershipEvidence))
        {
            yield return new InflatedOwnership(ownership);
        }

        foreach (string word in Terms.Written(claim))
        {
            string rank = Terms.Normalize(word);
            if (SeniorityClaims.Contains(rank) && !evidenceWords.Contains(rank))
            {
                yield return new InflatedOwnership(word);
            }
        }
    }

    // Something done in a role was done at that employer, under that title and in those years.
    private static string[] EvidenceOf(Fact fact) =>
        fact is AchievementFact(_, var role) ? [fact.Text, new RoleFact(role).Text] : [fact.Text];

    private static bool BelongsTo(Fact fact, Role scope) => fact switch
    {
        RoleFact(var role) => role.Id == scope.Id,
        AchievementFact(_, var role) => role.Id == scope.Id,
        EducationFact or SkillFact => false,
    };
}
