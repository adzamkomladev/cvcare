using System.Text.Json.Serialization;
using CvCare.Domain.Jobs;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Tailoring.Stages;

// What each stage's model answer looks like on the wire. These mirror the schemas in Assets, stay behind the stages
// that ask for them and are turned into domain types only after they are checked.

internal sealed record ReadJobAnswer(string Title, string Company, IReadOnlyList<RequirementAnswer> Requirements);

internal sealed record RequirementAnswer(
    string Text, string Quote, IReadOnlyList<string> Names, Importance Importance);

internal sealed record MatchAnswer(IReadOnlyList<MatchedRequirement> Matches);

internal sealed record MatchedRequirement(string RequirementId, Coverage Coverage, IReadOnlyList<string> FactIds);

internal sealed record ClaimsAnswer(IReadOnlyList<ClaimAnswer> Claims);

internal sealed record ClaimAnswer(string Text, IReadOnlyList<string> FactIds);

internal sealed record RepairAnswer(IReadOnlyList<RepairedClaim> Claims);

internal sealed record RepairedClaim(int Number, string Text, IReadOnlyList<string> FactIds);

internal sealed record PicturesAnswer(IReadOnlyList<string> Lines);

internal sealed record ProfileAnswer(
    string FullName,
    string Headline,
    IReadOnlyList<string> Summary,
    IReadOnlyList<RoleAnswer> Roles,
    IReadOnlyList<EducationAnswer> Education,
    IReadOnlyList<string> Skills);

/// <param name="Dates">The user's words that give them. Code reads the months.</param>
/// <param name="Achievements">The user's words, each from one sentence.</param>
internal sealed record RoleAnswer(
    string Title, string Employer, string Location, string Dates, IReadOnlyList<string> Achievements);

internal sealed record EducationAnswer(string Qualification, string Institution, string Dates);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(ReadJobAnswer))]
[JsonSerializable(typeof(MatchAnswer))]
[JsonSerializable(typeof(ClaimsAnswer))]
[JsonSerializable(typeof(RepairAnswer))]
[JsonSerializable(typeof(PicturesAnswer))]
[JsonSerializable(typeof(ProfileAnswer))]
internal sealed partial class AnswerJson : JsonSerializerContext;
