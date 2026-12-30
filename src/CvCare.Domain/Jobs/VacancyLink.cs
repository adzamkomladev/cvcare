using CvCare.Domain.Common;

namespace CvCare.Domain.Jobs;

public enum CvSource { Profile, General, Tailored, Edition, Imported }

/// <summary>Local context captured before a search can change. Never part of a tailoring prompt.</summary>
public sealed record SearchOrigin(Guid? PlanId, string Search, string Cv, JobApplicationId? CvId, DateTimeOffset Found)
{
    public CvSource Kind { get; init; }
    public bool Valid => Enum.IsDefined(Kind) && (Kind is CvSource.Edition or CvSource.Tailored) == CvId.HasValue
        && PlanId != Guid.Empty && Label(Search, 64) && Label(Cv, 180)
        && (CvId is null || CvId.Value.Value is { Length: > 0 and <= 64 });

    private static bool Label(string value, int limit) => !string.IsNullOrWhiteSpace(value)
        && value.Length <= limit && !value.Any(char.IsControl);
}

public sealed record VacancyLink(string Url, SearchOrigin? Origin = null)
{
    public bool Valid => Opportunity.Link(Url) is not null && Origin is not { Valid: false };
    public string Identity => Opportunity.IdentityFor(Url);

    public static VacancyLink? From(string address, VacancyLink? previous = null)
    {
        string url = address.Trim();
        if (Opportunity.Link(url) is null)
        {
            return null;
        }

        return previous?.Url == url ? previous : new(url);
    }
}
