using System.Text.Json.Serialization;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Tailoring.Stages;

// What each stage's model answer looks like on the wire. These mirror the schemas in Assets, stay inside this folder
// and are turned into domain types only after they are checked.

internal sealed record ReadJobAnswer(string Title, string Company, IReadOnlyList<RequirementAnswer> Requirements);

internal sealed record RequirementAnswer(
    string Text, string Quote, IReadOnlyList<string> Names, Importance Importance);

internal sealed record MatchAnswer(IReadOnlyList<MatchedRequirement> Matches);

internal sealed record MatchedRequirement(string RequirementId, Coverage Coverage, IReadOnlyList<string> FactIds);

internal sealed record ClaimsAnswer(IReadOnlyList<ClaimAnswer> Claims);

internal sealed record ClaimAnswer(string Text, IReadOnlyList<string> FactIds);

internal sealed record RepairAnswer(IReadOnlyList<RepairedClaim> Claims);

internal sealed record RepairedClaim(int Number, string Text, IReadOnlyList<string> FactIds);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(ReadJobAnswer))]
[JsonSerializable(typeof(MatchAnswer))]
[JsonSerializable(typeof(ClaimsAnswer))]
[JsonSerializable(typeof(RepairAnswer))]
internal sealed partial class AnswerJson : JsonSerializerContext;
