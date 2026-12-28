using CvCare.Domain.Common;

namespace CvCare.Domain.Grounding;

/// <summary>A sentence a model wants on the CV, and the facts it says back it up. Nothing here is trusted
/// yet.</summary>
public sealed record Claim(string Text, IReadOnlyList<FactId> FactIds);

/// <summary>What checking a claim came to.</summary>
public union ClaimVerdict(Supported, Unsupported);

public sealed record Supported;

public sealed record Unsupported(IReadOnlyList<ClaimIssue> Issues);

/// <summary>A reason a claim can't be used. Closed, so every kind has words for the user and for the model's second
/// attempt.</summary>
public closed record ClaimIssue;

public sealed record NoEvidence : ClaimIssue;

public sealed record UnknownFact(FactId Id) : ClaimIssue;

public sealed record EvidenceFromElsewhere(string FactText) : ClaimIssue;

public sealed record UnsupportedNumber(string Number) : ClaimIssue;

public sealed record ChangedMeaning : ClaimIssue;

public sealed record UnsupportedTerm(string Term) : ClaimIssue;

public sealed record InflatedOwnership(string Verb) : ClaimIssue;

/// <summary>All it cites says the opposite.</summary>
public sealed record DeniedByEvidence(string FactText) : ClaimIssue;

public sealed record WrongVoice(bool Summary) : ClaimIssue;

public sealed record UnsupportedProficiency(string Name) : ClaimIssue;

public static class ClaimIssueText
{
    extension(ClaimIssue issue)
    {
        /// <summary>The issue in a sentence that both the user and the model can act on.</summary>
        public string Describe() => issue switch
        {
            NoEvidence => "It cites no evidence.",
            UnknownFact(var id) => $"It cites \"{id}\", which isn't in the profile.",
            EvidenceFromElsewhere(var text) => $"It cites something done elsewhere: \"{text}\".",
            UnsupportedNumber(var number) => $"\"{number}\" isn't in the evidence it cites.",
            ChangedMeaning => "Keep the original measurement, direction, attribution and qualifications.",
            UnsupportedTerm(var term) => $"\"{term}\" isn't in the evidence it cites.",
            InflatedOwnership(var verb) => $"\"{verb}\" claims more responsibility than the evidence does.",
            DeniedByEvidence(var text) => $"Its evidence says that this isn't so: \"{text}\".",
            WrongVoice(true) => "Write in the first person. Start the sentence with I or My.",
            WrongVoice(false) => "Start with an action verb in the implied first person, such as Built or Build.",
            UnsupportedProficiency(var name) => $"Describe the work with {name} without claiming that proficiency.",
        };
    }
}
