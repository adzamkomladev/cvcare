using CvCare.Application.Ai;
using CvCare.Domain.Common;

namespace CvCare.Application.Tailoring;

public enum Detail
{
    Concise,
    Balanced,
    Detailed,
}

/// <summary>Choices for this run only. Only existing facts can be highlighted.</summary>
public sealed record TailoringOptions(Effort? Effort = null, Detail Detail = Detail.Balanced)
{
    public IReadOnlySet<FactId> Highlights { get; init; } = new HashSet<FactId>();

    internal int SummaryLimit => Detail switch { Detail.Concise => 1, Detail.Detailed => 3, _ => 2 };
    internal int BulletLimit => SummaryLimit * 2;

    internal string Length(bool summary) => (Detail, summary) switch
    {
        (Detail.Concise, true) => "Write one short sentence.",
        (Detail.Detailed, true) => "Write up to three specific sentences covering different strengths.",
        (_, true) => "Write one or two sentences.",
        (Detail.Concise, false) => "Choose the one or two most relevant bullets.",
        (Detail.Detailed, false) => "Cover distinct relevant projects and results in up to six bullets.",
        (_, false) => "Aim for three or four bullets when the evidence supports them.",
    };
}
