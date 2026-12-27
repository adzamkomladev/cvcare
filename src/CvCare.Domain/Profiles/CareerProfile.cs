using CvCare.Domain.Common;

namespace CvCare.Domain.Profiles;

/// <summary>Everything the candidate has told CvCare about themselves: the only source a CV may draw on.</summary>
public sealed record CareerProfile(
    ContactDetails Contact,
    string Headline,
    string Summary,
    IReadOnlyList<Role> Roles,
    IReadOnlyList<Education> Education,
    IReadOnlyList<Skill> Skills)
{
    public static CareerProfile Empty { get; } = new(ContactDetails.Empty, "", "", [], [], []);

    public IReadOnlyList<ProfileSection> Sections { get; init; } = [];

    public bool HasEvidence => Roles.Any(role => role.Achievements.Count > 0)
        || Sections.Any(section => section.Entries.Count > 0) || Education.Count > 0 || Skills.Count > 0;

    /// <summary>What a good CV still lacks, the most useful to add first. One of each is enough: it never asks for more
    /// than there is to say.</summary>
    public IReadOnlyList<ProfileNeed> Missing => [.. Enum.GetValues<ProfileNeed>().Where(need => !Has(need))];

    private bool Has(ProfileNeed need) => need switch
    {
        ProfileNeed.Contact => IsSaid(Contact.FullName) && (IsSaid(Contact.Email) || IsSaid(Contact.Phone)),
        ProfileNeed.Experience => Roles.Count > 0 || Sections.Any(section => section.Entries.Count > 0),
        ProfileNeed.Achievements => Has(ProfileNeed.Experience) && Roles.All(role => role.Achievements.Count > 0),
        ProfileNeed.Skills => Skills.Count > 0,
        ProfileNeed.Headline => IsSaid(Headline),
        _ => IsSaid(Summary),
    };

    private static bool IsSaid(string text) => !string.IsNullOrWhiteSpace(text);
}

public sealed record ContactDetails(string FullName, string Email, string Phone, string Location, string Website)
{
    public static ContactDetails Empty { get; } = new("", "", "", "", "");
}

/// <summary>A job held. Its id is a fact's: a claim may cite holding the role itself.</summary>
public sealed record Role(
    FactId Id,
    string Title,
    string Employer,
    string Location,
    Period Period,
    IReadOnlyList<Achievement> Achievements);

/// <summary>One thing done in a role, in the candidate's own words.</summary>
public sealed record Achievement(FactId Id, string Text);

public sealed record Education(FactId Id, string Qualification, string Institution, Period? Period);

public sealed record Skill(FactId Id, string Name);
