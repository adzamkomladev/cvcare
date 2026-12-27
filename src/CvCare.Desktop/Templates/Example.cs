using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Templates;

/// <summary>For gallery previews before a profile exists. Only the selected layout leaves the gallery.</summary>
internal static class Example
{
    public static CareerProfile Profile { get; } = new(
        new ContactDetails("Alex Morgan", "alex@example.com", "", "Leeds", ""),
        "Product designer", "I design accessible software for public services.",
        [new CvCare.Domain.Profiles.Role(new FactId("r"), "Product designer", "Example Studio", "Leeds",
            new Period(new DateOnly(2022, 1, 1), null),
            [new Achievement(new FactId("a"), "Designed a booking service with local libraries"),
                new Achievement(new FactId("b"), "Tested prototypes with library staff and visitors")])],
        [new Education(new FactId("e"), "BA Design", "Example University", null)],
        [new Skill(new FactId("s"), "Prototyping"), new Skill(new FactId("t"), "User research")]);
}
