using CvCare.Domain.Common;
using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;

namespace CvCare.Domain.Tailoring;

public enum LineOrigin
{
    /// <summary>The candidate's own words, untouched.</summary>
    Original,

    /// <summary>Reworded for the job by the model, and passed by the claim checker.</summary>
    Tailored,
}

/// <summary>A line of a CV and the facts it stands on.</summary>
public sealed record CvLine(string Text, LineOrigin Origin, IReadOnlyList<Citation> Evidence);

/// <summary>A role as the CV shows it. Everything but the lines is copied from the profile, never from a
/// model.</summary>
public sealed record CvRole(
    FactId RoleId,
    string Title,
    string Employer,
    string Location,
    Period Period,
    IReadOnlyList<CvLine> Lines);

public enum Coverage
{
    None,
    Partial,
    Strong,
}

/// <summary>How far the profile answers one requirement, and with what.</summary>
public sealed record RequirementMatch(Requirement Requirement, Coverage Coverage, IReadOnlyList<Citation> Evidence);

/// <summary>Something the model wrote that the evidence didn't support, and why it isn't in the CV.</summary>
public sealed record RejectedClaim(string Text, IReadOnlyList<string> Reasons);

/// <summary>A CV for one job, with the record of how each part of it was arrived at.</summary>
public sealed record TailoredCv(
    ContactDetails Contact,
    string Headline,
    IReadOnlyList<CvLine> Summary,
    IReadOnlyList<CvRole> Roles,
    IReadOnlyList<Education> Education,
    IReadOnlyList<Skill> Skills,
    IReadOnlyList<RequirementMatch> Matches,
    IReadOnlyList<RejectedClaim> Rejected,
    IReadOnlyList<string> Notes)
{
    public IReadOnlyList<ProfileSection> Sections { get; init; } = [];
}
