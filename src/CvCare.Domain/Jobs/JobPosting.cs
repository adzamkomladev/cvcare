using CvCare.Domain.Common;

namespace CvCare.Domain.Jobs;

/// <summary>An advert as the user pasted it.</summary>
public sealed record JobPosting(string Text)
{
    public VacancyLink? Source { get; init; }
}

public enum Importance
{
    MustHave,
    NiceToHave,
}

/// <summary>One thing the job asks for.</summary>
/// <param name="Id">Its id within the advert.</param>
/// <param name="Text">What it is, in a few words.</param>
/// <param name="Quote">The words of the advert that ask for it.</param>
/// <param name="Names">The tools, products and organisations those words name.</param>
/// <param name="Importance">Whether the job can be had without it.</param>
public sealed record Requirement(
    RequirementId Id, string Text, string Quote, IReadOnlyList<string> Names, Importance Importance);

/// <summary>An advert, understood: what the job is and what it asks for.</summary>
public sealed record JobBrief(string Title, string Company, IReadOnlyList<Requirement> Requirements);
