namespace CvCare.Domain.Profiles;

/// <summary>What a profile needs before a good CV can be made from it.</summary>
public enum ProfileNeed
{
    /// <summary>A name, and an email address or a phone number.</summary>
    Contact,

    /// <summary>A role, or projects, volunteering or the like where there hasn't been one yet.</summary>
    Experience,

    /// <summary>Something done in every role.</summary>
    Achievements,
    Skills,
    Headline,
    Summary,
}
