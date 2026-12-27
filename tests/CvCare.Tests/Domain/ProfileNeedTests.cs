using CvCare.Domain.Profiles;
using CvCare.Tests.Support;

namespace CvCare.Tests.Domain;

public sealed class ProfileNeedTests
{
    [Fact]
    public void An_empty_profile_lacks_everything() =>
        Assert.Equal(Enum.GetValues<ProfileNeed>(), CareerProfile.Empty.Missing);

    [Fact]
    public void A_profile_with_one_of_each_lacks_nothing() =>
        Assert.Empty((Sample.Profile with { Summary = "I build services.", Skills = [Sample.Profile.Skills[0]] }).Missing);

    [Fact]
    public void A_role_nothing_is_said_about_is_asked_about() =>
        Assert.Contains(ProfileNeed.Achievements,
            (Sample.Profile with { Roles = [Sample.Acme, Sample.Acme with { Achievements = [] }] }).Missing);

    [Fact]
    public void Somebody_without_a_job_yet_can_have_a_complete_profile()
    {
        CareerProfile student = Sample.Profile with
        {
            Summary = "I am learning.",
            Roles = [],
            Sections = [new ProfileSection("Projects", [new SectionEntry(new("p1"), "Built a weather app")])],
        };

        Assert.Empty(student.Missing);
    }
}
