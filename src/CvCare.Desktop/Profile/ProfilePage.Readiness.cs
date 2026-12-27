using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Profiles;
using Role = CushtyUI.Role;

namespace CvCare.Desktop.Profile;

/// <summary>What the saved profile still lacks, and the way to it. A complete profile isn't told about it.</summary>
public sealed partial class ProfilePage
{
    private static readonly int Needs = Enum.GetValues<ProfileNeed>().Length;

    private IReadOnlyList<ProfileNeed> _missing = [];
    private bool _guided;
    internal string Initials { get; private set; } = "";

    private void Readiness()
    {
        if (!_guided || Overview || Cramped || _missing.Count == Needs && _part == Part.About)
        {
            return;
        }

        int there = Needs - _missing.Count;
        bool ready = _missing.Count == 0;
        using (Centred(Row(id: "readiness")).PadBottom(20))
        using (Row().Grow().MaxWidth(PageWidth).Gap(16).ItemsCenter().Pad(16).Radius(Colors.CardRadius)
            .Fill(Colors.App<Shades>().Quiet))
        {
            using (CurrentUi.Ring(56, Format($"{there} of {Needs} parts of your profile are there"),
                new Arc(ready ? Colors.Success : Colors.Accent, (float)there / Needs)))
            {
                if (ready)
                {
                    Icon(Icons.Check, role: Role.Decoration).Size(22).TextColor(Colors.Success);
                }
                else
                {
                    Text($"{there}/{Needs}").Role(Role.Decoration).Small().Bold();
                }
            }

            (string title, string about) = ready ? ("Your profile is ready", "Every part a good CV needs is there.") : Next();
            using (Column().Share().Gap(2))
            {
                Text(title).Bold().Wrap();
                Text(about).Small().Muted().Wrap();
            }

            if (ready && !_edited)
            {
                Button("Tailor a CV", LeaveCommand);
            }
            else if (!ready)
            {
                Button("Go to it", MendCommand);
            }
        }
    }

    private (string Title, string About) Next() => _missing[0] switch
    {
        ProfileNeed.Contact => ("Next, how to reach you", "Your name, and an email address or a phone number."),
        ProfileNeed.Experience => ("Next, your experience", "A job you've had. No job yet? Add a project under More."),
        ProfileNeed.Achievements => ("Next, what you did", "One thing you did in each role gives the CV something to stand on."),
        ProfileNeed.Skills => ("Next, your skills", "The tools and abilities you'd be happy to be asked about."),
        ProfileNeed.Headline => ("Next, a headline", "The job you do, in a few words."),
        _ => ("Last, a summary", "A few sentences on what you do."),
    };

    private static Part PartOf(ProfileNeed need) => need switch
    {
        ProfileNeed.Experience or ProfileNeed.Achievements => Part.Experience,
        ProfileNeed.Skills => Part.Skills,
        _ => Part.About,
    };

    // The guide stays once it has been shown, so that the ring is seen to close.
    private void Measure()
    {
        Initials = Brand.Initials(workspace.Profile.Contact.FullName);
        _missing = workspace.Profile.Missing;
        _guided |= _missing.Count > 0;
    }

    // To the part the next thing goes in, with the role that has nothing said about it opened.
    [Command]
    private void Mend()
    {
        ProfileNeed next = _missing[0];
        Show(PartOf(next));
        if (next is ProfileNeed.Achievements)
        {
            _open = _form.Roles.Find(role => string.IsNullOrWhiteSpace(role.Achievements.Value));
        }
    }

    [Command]
    private void Leave() => open(Section.Tailor);
}
