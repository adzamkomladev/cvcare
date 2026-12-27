using CvCare.Application;
using CvCare.Application.Ports;
using CvCare.Desktop.Components;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Profile;

/// <summary>Where the candidate says what is true about them. Every CV is made from what is here and nothing
/// else.</summary>
public sealed partial class ProfilePage(Workspace workspace, ToastState toasts) : Page
{
    private const float Stacked = 640;

    private ProfileForm _form = new(CareerProfile.Empty);
    private bool _edited;

    /// <summary>Fills the form from the saved profile.</summary>
    public void ShowSaved()
    {
        _form = new ProfileForm(workspace.Profile);
        _edited = false;
    }

    protected override void Render()
    {
        using (Content("Profile").Pad(24).Gap(16))
        {
            if (workspace.ProfileProblem is { } problem)
            {
                Text("Profile").Title();
                Banner(NoticeKind.Error, problem);
                Text("Repair or move that file, then open CvCare again. Until then the profile can't be changed.").Wrap();
                return;
            }

            Header();
            using (Column(id: "profile").Grow().Gap(16).ScrollY().Scrollbars(gutter: true))
            {
                About();
                Roles();
                Education();
                Skills();
            }
        }
    }

    private void Header()
    {
        using (Row().Gap(12).ItemsCenter())
        {
            Text("Profile").Title().Grow();
            if (_edited)
            {
                Text("Not saved yet").Muted();
            }

            Button("Save", SaveCommand, ButtonKind.Primary).Disabled(!_edited);
        }
    }

    private void About()
    {
        using (Card(Axis.Column).AsPanel())
        {
            Text("About you").Heading();
            using (Pair("name"))
            {
                Input("Full name", _form.FullName, error: _form.NameError);
                Input("Headline", _form.Headline, hint: "The job you do, such as Backend engineer");
            }

            using (Pair("contact"))
            {
                Input("Email", _form.Email);
                Input("Phone", _form.Phone);
            }

            using (Pair("place"))
            {
                Input("Location", _form.Location);
                Input("Website", _form.Website);
            }

            Lines("Summary", _form.Summary, "Used as it is if no better one can be written from your facts");
        }
    }

    private void Skills()
    {
        using (Card(Axis.Column).AsPanel())
        {
            Text("Skills").Heading();
            Lines("Your skills", _form.Skills, "One a line");
        }
    }

    // Two fields side by side, or one over the other when there isn't the room.
    private Container<Command> Pair(string id) =>
        Row(id: id).Gap(12).ItemsStart().Direction(Below(Stacked) ? Axis.Column : Axis.Row);

    private void Input(string label, TextEditor editor, string? hint = null, string? error = null)
    {
        bool stacked = Below(Stacked);
        using (Field(label, error, hint, id: label).FillWidth(stacked).Share(!stacked))
        {
            TextField(editor).OnChange(EditedCommand);
        }
    }

    private void Lines(string label, TextEditor editor, string hint)
    {
        using (Field(label, null, hint, id: label).FillWidth())
        {
            TextField(editor).MinHeight(96).OnChange(EditedCommand);
        }
    }

    [Command]
    private void Edited() => _edited = true;

    [Command]
    private async void Save()
    {
        if (_form.Read() is not { } profile)
        {
            toasts.Show("Some fields need another look", NoticeKind.Error);
            return;
        }

        try
        {
            await workspace.SaveProfileAsync(profile, CancellationToken.None);
            _edited = false;
            toasts.Show("Profile saved", NoticeKind.Success);
        }
        catch (StorageException problem)
        {
            toasts.Show(problem.Message, NoticeKind.Error);
        }
    }
}
