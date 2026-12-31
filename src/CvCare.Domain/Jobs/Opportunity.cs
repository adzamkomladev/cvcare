using CvCare.Domain.Evidence;
using CvCare.Domain.Grounding;

namespace CvCare.Domain.Jobs;

public sealed record AdvertDeadline(DateOnly? Closes, DateOnly ReadOn);

/// <summary>A cited search result. Its excerpt isn't a job description or evidence about the candidate.</summary>
public sealed record Opportunity(string Title, string Url, string Excerpt)
{
    public VacancyTerms? Conditions { get; init; }
    public AdvertCheck? Check { get; init; }
    public bool Archived { get; init; }
    public Guid? Group { get; init; }
    public bool Preferred { get; init; }
    public IReadOnlyList<string> Separate { get; init => field = value is { Count: 0 } ? [] : value; } = [];
    public AdvertDeadline? ReviewedDate { get; init; }
    public DateOnly? Deadline => ReviewedDate is { } review ? review.Closes : JobSignals.ClosingDate(Excerpt);
    public string DateSource => ReviewedDate is not null ? "Advert" : IsSummary ? "AI summary · verify date" : "Excerpt";
    public SearchOrigin? Origin { get; init; }
    public bool IsSummary { get; init; }

    public static Uri? Link(string address) =>
        address is { Length: > 0 and <= 2048 } && !address.Any(char.IsControl)
        && Uri.TryCreate(address, UriKind.Absolute, out Uri? uri)
        && uri is { Scheme: "https", IsDefaultPort: true, IsLoopback: false, UserInfo.Length: 0, HostNameType: UriHostNameType.Dns }
        && uri.Host.Contains('.') ? uri : null;

    // Reuse the canonical link in ranking, source matching and application lookups.
    // A record copy that changes Url must compute a fresh identity.
    private readonly string _identity = IdentityFor(Url);
    public string Url
    {
        get;
        init
        {
            field = value;
            _identity = IdentityFor(value);
        }
    } = Url;
    public string Identity => _identity;

    public static string IdentityFor(string url)
    {
        if (Link(url) is not { } uri)
        {
            return "";
        }

        string query = string.Join('&', uri.Query.TrimStart('?').Split('&').Where(part =>
            !part.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)));
        return new UriBuilder(uri) { Query = query, Fragment = "" }.Uri.AbsoluteUri;
    }

    public bool Usable => Conditions is not { Valid: false } && Check is not { Valid: false } && Group != Guid.Empty && (!Preferred || Group.HasValue)
        && Separate is not null && Separate.All(id => id is { Length: > 0 and <= 8192 })
        && Origin is not { Valid: false } && Title is { Length: > 0 and <= 240 } && Excerpt is { Length: > 0 and <= 600 }
        && Identity.Length > 0 && !Title.Any(char.IsControl) && !Excerpt.Any(char.IsControl);
}

public sealed record Fit(string[] Shared, string[] Check)
{
    // Only report words in common. A mention cannot establish proficiency or eligibility.
    public static Fit Compare(string excerpt, FactBook book, EvidenceIndex index)
    {
        string[] names = [.. Terms.Named(excerpt)];
        string[] terms = [.. JobTerms.Keywords(excerpt).Where(word => word.Length > 1 || word == "C").Take(64)];
        List<string> shared = [];
        List<string> check = [];
        foreach (string term in terms)
        {
            if (term is "Hybrid" or "Remote" or "Onsite" or "UK")
            {
                continue;
            }

            if (index.Match(term, [term]).Evidence.Any(c => book[c.Id] switch
                {
                    RoleFact role => JobTerms.Contains(role.Role.Title, term),
                    EducationFact education => JobTerms.Contains(education.Education.Qualification, term),
                    _ => true,
                }))
            {
                shared.Add(term);
            }
            else if ((names.Contains(term) || excerpt.Contains(term + " is a plus", StringComparison.OrdinalIgnoreCase)
                || excerpt.Contains(term + " required", StringComparison.OrdinalIgnoreCase))
                && !excerpt.Contains("in " + term, StringComparison.Ordinal))
            {
                check.Add(term);
            }
        }

        return new Fit([.. shared.Take(6)], [.. check.Take(4)]);
    }
}
