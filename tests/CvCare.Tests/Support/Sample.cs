using CvCare.Domain.Common;
using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;
using Role = CvCare.Domain.Profiles.Role;

namespace CvCare.Tests.Support;

/// <summary>One made-up career that every test can lean on.</summary>
internal static class Sample
{
    public const string AdvertText =
        "Globex seeks a platform engineer. You have run Kubernetes in production. Terraform is a plus.";

    public static readonly Achievement Migration =
        new(new FactId("a1"), "Helped move 12 services to Kubernetes, cutting deploy time by 40%");

    public static readonly Achievement Billing =
        new(new FactId("a2"), "Built a billing API in C# that handles 2 million requests a day");

    public static readonly Achievement Support =
        new(new FactId("b1"), "Managed a support desk of five people");

    public static readonly Role Acme = new(
        new FactId("r1"), "Backend engineer", "Acme", "Leeds", Months(2021, 3, null), [Migration, Billing]);

    public static readonly Role Initech = new(
        new FactId("r2"), "Support lead", "Initech", "York", Months(2018, 1, 2021), [Support]);

    public static readonly CareerProfile Profile = new(
        new ContactDetails("Ada Example", "ada@example.com", "", "Leeds", ""),
        "Backend engineer",
        "I build dependable services.",
        [Acme, Initech],
        [new Education(new FactId("e1"), "BSc Computing", "Leeds University", null)],
        [new Skill(new FactId("s1"), "Go"), new Skill(new FactId("s2"), "Kubernetes")]);

    public static readonly IReadOnlyList<Requirement> Requirements =
    [
        new(new RequirementId("q1"), "Kubernetes", "run Kubernetes in production", ["Kubernetes"], Importance.MustHave),
        new(new RequirementId("q2"), "Terraform", "Terraform is a plus", ["Terraform"], Importance.NiceToHave),
    ];

    public static readonly JobBrief Brief = new("Platform engineer", "Globex", Requirements);

    public static readonly TailoredCv Cv = new(
        Profile.Contact,
        Profile.Headline,
        [new CvLine("Moves services to Kubernetes", LineOrigin.Tailored, [new Citation(Migration.Id, Migration.Text)])],
        [new CvRole(Acme.Id, Acme.Title, Acme.Employer, Acme.Location, Acme.Period,
            [new CvLine(Billing.Text, LineOrigin.Original, [new Citation(Billing.Id, Billing.Text)])])],
        Profile.Education,
        Profile.Skills,
        [new RequirementMatch(Requirements[1], Coverage.None, [])],
        [new RejectedClaim("Led everything", ["It cites no evidence."])],
        ["A note"]);

    private static Period Months(int year, int month, int? endYear) =>
        new(new DateOnly(year, month, 1), endYear is { } end ? new DateOnly(end, 2, 1) : null);
}
