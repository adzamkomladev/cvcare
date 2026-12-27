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
public sealed record CvLine(string Text, LineOrigin Origin, IReadOnlyList<Citation> Evidence)
{
    /// <summary>Something done, as the candidate put it.</summary>
    public static CvLine Of(Achievement achievement) =>
        new(achievement.Text, LineOrigin.Original, [new Citation(achievement.Id, achievement.Text)]);

    /// <summary>The candidate's own summary, which may be none.</summary>
    public static IReadOnlyList<CvLine> OfSummary(string summary) =>
        string.IsNullOrWhiteSpace(summary) ? [] : [new CvLine(summary.Trim(), LineOrigin.Original, [])];
}

/// <summary>A role as the CV shows it. Everything but the lines is copied from the profile, never from a
/// model.</summary>
public sealed record CvRole(
    FactId RoleId,
    string Title,
    string Employer,
    string Location,
    Period Period,
    IReadOnlyList<CvLine> Lines)
{
    public static CvRole Of(Role role, IEnumerable<CvLine> lines) =>
        new(role.Id, role.Title, role.Employer, role.Location, role.Period, [.. lines]);
}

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

    /// <summary>Whether it was matched by words alone, which makes the score an estimate.</summary>
    public bool Estimated { get; init; }

    /// <summary>How well it matches the job, from 0 to 100, or null when there was nothing to match.</summary>
    public int? Score => MatchScore.Of(Matches);

    /// <summary>How many of the job's requirements the profile answers, in full or in part.</summary>
    public int Shown => Matches.Count(match => match.Coverage is not Coverage.None);

    /// <summary>How many of them it answers in full.</summary>
    public int ShownInFull => Matches.Count(match => match.Coverage is Coverage.Strong);

    /// <summary>The CV with nothing counted as shown that its reader won't find in it. What was left out keeps its
    /// evidence, so that the user can ask for it.</summary>
    public TailoredCv CountingOnlyWhatItShows()
    {
        HashSet<FactId> printed =
        [
            .. Roles.Select(role => role.RoleId), .. Education.Select(education => education.Id), .. Skills.Select(skill => skill.Id),
            .. Sections.SelectMany(section => section.Entries).Select(entry => entry.Id),
            .. Summary.Concat(Roles.SelectMany(role => role.Lines)).SelectMany(line => line.Evidence).Select(cited => cited.Id),
        ];
        return this with
        {
            Matches = [.. Matches.Select(match => match.Evidence.Any(cited => printed.Contains(cited.Id)) ? match
                : match with { Coverage = Coverage.None })],
        };
    }
}
