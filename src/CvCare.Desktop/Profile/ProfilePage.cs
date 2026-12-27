using CvCare.Application;
using CvCare.Application.Ports;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Profile;

/// <summary>Where the candidate says what is true about them. Every CV is made from what is here and nothing
/// else.</summary>
public sealed partial class ProfilePage(Workspace workspace, ToastState toasts, IResumeReader imports) : SectionPage
{
    private ProfileForm _form = new(CareerProfile.Empty);
    private bool _edited;
    private bool _saving;
    private int _revision;

    /// <summary>Fills the form from the saved profile.</summary>
    public void ShowSaved()
    {
        _form = new ProfileForm(workspace.Profile);
        _edited = false;
        _imported = false;
    }

    protected override void Render()
    {
        using (Content("Profile - CV Care").OnFileDrop(DropCommand))
        {
            if (workspace.ProfileProblem is { } problem)
            {
                using (Header("Profile", "What is true about you."))
                {
                }

                using (Body("problem"))
                {
                    Banner(NoticeKind.Error, problem);
                    Text("Repair or move that file, then open CV Care again. Until then the profile can't be changed.")
                        .Wrap();
                }

                return;
            }

            using (Header("Profile", "What is true about you. Every CV is made from this, and nothing else."))
            {
                if (_edited)
                {
                    Text("Not saved yet").Small().Muted();
                }

                if (!_importing)
                {
                    Button(Symbols.Import, "Import CV", ImportCommand);
                    Button("Save", SaveCommand, ButtonKind.Primary).Bold().Disabled(!_edited || _saving);
                }
            }

            if (_importing)
            {
                ImportPanel();
                return;
            }

            Parts();
            using (TabPanel(id: (int)_part, label: "Part").Grow())
            {
                using (Body("profile"))
                {
                    ImportNotice();
                    OpenPart();
                }
            }
        }
    }

    private void About()
    {
        using (Panel("Contact", "Shown at the top of your CV. The AI never changes these.", Symbols.Person))
        {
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
        }

        using (Panel("Summary", "A few sentences on what you do."))
        {
            Lines("Your summary", _form.Summary, "Used as it is if no better one can be written from your facts");
        }
    }

    private void Skills()
    {
        using (Panel("Skills", "The tools, languages and abilities you'd be happy to be asked about.", Symbols.Sparkle))
        {
            Lines("Your skills", _form.Skills, "One a line", height: 240);
        }
    }

    [Command]
    private void Edited()
    {
        _revision++;
        _edited = true;
    }

    [Command]
    private async void Save()
    {
        if (_form.Read() is not { } profile)
        {
            _part = PartToMend();
            toasts.Show("Some fields need another look", NoticeKind.Error);
            return;
        }

        int revision = _revision;
        _saving = true;
        try
        {
            await workspace.SaveProfileAsync(profile, CancellationToken.None);
            if (_revision == revision)
            {
                _edited = _imported = false;
                _source.Value = "";
            }

            toasts.Show("Profile saved", NoticeKind.Success);
        }
        catch (StorageException problem)
        {
            toasts.Show(problem.Message, NoticeKind.Error);
        }
        finally
        {
            _saving = false;
        }
    }
}
