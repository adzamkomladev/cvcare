namespace CvCare.Desktop.Profile;

/// <summary>The parts the profile is shown in, one at a time.</summary>
public sealed partial class ProfilePage
{
    private Part _part = Part.About;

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
        using (Tabs(label: "Parts of your profile").PadX(20).PadTop(4).BorderBottom(1, Colors.Border))
        {
            Tab("About you", _part is Part.About, ShowCommand(Part.About), id: (int)Part.About);
            Tab("Experience", _part is Part.Experience, ShowCommand(Part.Experience), count: _form.Roles.Count, id: (int)Part.Experience);
            Tab("Education", _part is Part.Education, ShowCommand(Part.Education), count: _form.Education.Count, id: (int)Part.Education);
            Tab("Skills", _part is Part.Skills, ShowCommand(Part.Skills), id: (int)Part.Skills);
            Tab("More", _part is Part.More, ShowCommand(Part.More), count: _form.Sections.Count, id: (int)Part.More);
        }
    }

    private void OpenPart()
    {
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

    [Command]
    private void Show(Part part) => _part = part;
}
