using CvCare.Desktop.Components;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Profile;

/// <summary>The parts the profile is shown in, one at a time.</summary>
public sealed partial class ProfilePage
{
    private Part _part = Part.About;
    private bool _onwards;

    private enum Part
    {
        About,
        Experience,
        Education,
        Skills,
        More,
    }

    private void Parts()
    {
        Readiness();
        using (Bar())
        using (CurrentUi.TabStrip("Parts of your profile"))
        {
            Tab("About you", _part is Part.About, ShowCommand(Part.About), id: (int)Part.About);
            Tab("Experience", _part is Part.Experience, ShowCommand(Part.Experience), count: _form.Roles.Count, id: (int)Part.Experience);
            Tab("Education", _part is Part.Education, ShowCommand(Part.Education), count: _form.Education.Count, id: (int)Part.Education);
            Tab("Skills", _part is Part.Skills, ShowCommand(Part.Skills), id: (int)Part.Skills);
            Tab("More", _part is Part.More, ShowCommand(Part.More), count: _form.Sections.Count, id: (int)Part.More);
        }

        using (TabPanel(id: (int)_part, label: "Part").Grow().Morph("part").Transition(Moves.Part(_onwards)))
        using (Body("profile"))
        {
            ImportNotice();
            switch (_part)
            {
                case Part.About:
                    About();
                    break;
                case Part.Experience:
                    Roles();
                    break;
                case Part.Education:
                    Education();
                    break;
                case Part.Skills:
                    Skills();
                    break;
                default:
                    Sections();
                    break;
            }
        }
    }

    // What is wrong may be out of sight, so the part it is on is shown and the entry it is in opened.
    private void ShowWhatToMend()
    {
        _open = _form.Mistaken;
        Show(_open switch
        {
            RoleForm => Part.Experience,
            EducationForm => Part.Education,
            SectionForm => Part.More,
            _ => Part.About,
        });
    }

    [Command]
    private void Show(Part part)
    {
        _onwards = part > _part;
        _part = part;
    }
}
