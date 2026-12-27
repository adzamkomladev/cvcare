using System.Text.Json.Serialization.Metadata;
using CvCare.Application.Ai;

namespace CvCare.Application.Tailoring.Stages;

/// <summary>One question put to the model. Its prompt and answer schema are Assets/{name}.md and .json.</summary>
internal sealed record Stage<TAnswer>(string Name, JsonTypeInfo<TAnswer> Answer, Effort Effort)
{
    public string Instructions { get; } = Assets.Read($"{Name}.md");

    public string Schema { get; } = Assets.Read($"{Name}.json");
}

internal static class Stage
{
    public static readonly Stage<ReadJobAnswer> ReadJob =
        new("read-job", AnswerJson.Default.ReadJobAnswer, Effort.Low);

    public static readonly Stage<MatchAnswer> MatchEvidence =
        new("match-evidence", AnswerJson.Default.MatchAnswer, Effort.Medium);

    public static readonly Stage<ClaimsAnswer> WriteRole =
        new("write-role", AnswerJson.Default.ClaimsAnswer, Effort.Medium);

    public static readonly Stage<ClaimsAnswer> WriteSummary =
        new("write-summary", AnswerJson.Default.ClaimsAnswer, Effort.Medium);

    public static readonly Stage<RepairAnswer> RepairClaims =
        new("repair-claims", AnswerJson.Default.RepairAnswer, Effort.Medium);

    public static readonly Stage<PicturesAnswer> ReadPictures =
        new("read-pictures", AnswerJson.Default.PicturesAnswer, Effort.Low);

    public static readonly Stage<ProfileAnswer> DraftProfile =
        new("draft-profile", AnswerJson.Default.ProfileAnswer, Effort.Medium);
}

internal static class Assets
{
    public static string Read(string file)
    {
        using Stream stream = typeof(Assets).Assembly.GetManifestResourceStream($"stages/{file}")
            ?? throw new InvalidOperationException($"The stage asset {file} isn't in the build.");
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }
}
