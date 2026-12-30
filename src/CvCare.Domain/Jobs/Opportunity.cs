using CvCare.Domain.Evidence;
using CvCare.Domain.Grounding;

namespace CvCare.Domain.Jobs;

/// <summary>A cited search result. Its excerpt isn't a job description or evidence about the candidate.</summary>
public sealed record Opportunity(string Title, string Url, string Excerpt)
{
    public static Uri? Link(string address) =>
        address is { Length: > 0 and <= 2048 } && !address.Any(char.IsControl)
        && Uri.TryCreate(address, UriKind.Absolute, out Uri? uri)
        && uri is { Scheme: "https", IsDefaultPort: true, IsLoopback: false, UserInfo.Length: 0, HostNameType: UriHostNameType.Dns }
        && uri.Host.Contains('.') ? uri : null;

    public string Identity
    {
        get
        {
            if (Link(Url) is not { } uri)
            {
                return "";
            }

            string query = string.Join('&', uri.Query.TrimStart('?').Split('&').Where(part =>
                !part.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)));
            return new UriBuilder(uri) { Query = query, Fragment = "" }.Uri.AbsoluteUri;
        }
    }

    public bool Usable => Title is { Length: > 0 and <= 240 } && Excerpt is { Length: > 0 and <= 600 }
        && Link(Url) is not null && !Title.Any(char.IsControl) && !Excerpt.Any(char.IsControl);
}

public sealed record Fit(string[] Shared, string[] Check)
{
    // Only report words in common. A mention cannot establish proficiency or eligibility.
    public static Fit Compare(string excerpt, FactBook book)
    {
        EvidenceIndex index = new(book);
        string[] terms = [.. JobTerms.Keywords(excerpt).Where(word => word.Length > 1 || word == "C").Take(64)];
        List<string> shared = [];
        List<string> check = [];
        foreach (string term in terms)
        {
            if (index.Match(term, [term]).Evidence.Length > 0)
            {
                shared.Add(term);
            }
            else if (Terms.Named("with " + term).Any())
            {
                check.Add(term);
            }
        }

        return new Fit([.. shared.Take(6)], [.. check.Take(4)]);
    }
}
