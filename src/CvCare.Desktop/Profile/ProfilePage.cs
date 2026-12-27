using CvCare.Application;
using CvCare.Application.Ports;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Profile;

/// <summary>Where the candidate says what is true about them. Every CV is made from what is here and nothing
/// else.</summary>
public sealed partial class ProfilePage(Workspace workspace, ToastState toasts, IResumeReader imports, Action<Section> open)
    : SectionPage
{
    private ProfileForm _form = new(CareerProfile.Empty);
    private bool _edited;
    private bool _saving;
    private bool _savingEvidence;
    private int _revision;

    internal bool Busy => _saving || _savingEvidence || _importing;

    internal async Task SaveEvidenceAsync(CareerProfile updated, CancellationToken cancellation)
    {
        _savingEvidence = true;
        try
        {
            await workspace.SaveProfileAsync(updated, cancellation);
            ShowSaved();
        }
        finally
        {
            _savingEvidence = false;
        }
    }

    /// <summary>Fills the form from the saved profile.</summary>
    public void ShowSaved()
    {
        _form = new ProfileForm(workspace.Profile);
        _open = null;
        _edited = _imported = _editing = false;
        Measure();
    }

    protected override void Render()
    {
        if (_savingEvidence)
        {
            Spinner(label: "Saving your evidence");
            return;
        }

        using (Content("Profile - CV Care").OnFileDrop(DropCommand))
        {
            using (Header("Profile", Below(620) ? "" : "Your experience, skills and contact details for every CV."))
            {
                if (workspace.ProfileProblem is null && !_importing)
                {
                    Button(Symbols.Import, "Import CV", ImportCommand).MinHeight(36);
                    if (Overview)
                    {
                        Button(Symbols.Sparkle, "Tailor a CV", LeaveCommand, ButtonKind.Primary).Bold().MinHeight(36);
                    }
                    else
                    {
                        Button("Save", SaveCommand, ButtonKind.Primary).Bold().Shortcut(Keys.S, KeyModifiers.Ctrl)
                            .Disabled(!_edited || _saving).MinHeight(36);
                    }
                }
            }

            if (workspace.ProfileProblem is { } problem)
            {
                using (Body("problem"))
                {
                    Banner(NoticeKind.Error, problem);
                    Text("Repair or move that file, then open CV Care again. Until then the profile can't be changed.").Wrap();
                }
            }
            else if (_importing)
            {
                ImportPanel();
            }
            else
            {
                Parts();
            }
        }
    }

    private void About()
    {
        if (Overview)
        {
            ProfileOverview();
            return;
        }

        if (_missing.Count == Needs && !_imported)
        {
            using (Row().Gap(14).ItemsCenter().Pad(16).Radius(Colors.CardRadius).Fill(Colors.Well))
            {
                Icon(Symbols.Import, role: CushtyUI.Role.Decoration).Size(26).TextColor(Colors.AccentText);
                using (Column().Share().Gap(4))
                {
                    Text("Already have a CV?").Bold();
                    Text("Drop it here to review your details, or start typing below.").Small().Muted().Wrap();
                }
            }
        }

        using (Sheet("contact-details"))
        {
            using (Row().Gap(12).ItemsCenter().WrapItems())
            {
                Heading(Symbols.Person, "Contact details");
                Spacer();
                if (_editing && !_edited)
                {
                    Button("Cancel", EndEditCommand, ButtonKind.Link);
                }
            }

            using (Pair("name"))
            {
                Input("Full name", _form.FullName, error: _form.NameError);
                Input("Headline", _form.Headline);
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

        using (Sheet("summary"))
        {
            Lines("Your summary", _form.Summary, "Describe your work in a few sentences, in your own voice.");
        }
    }

    private void Skills()
    {
        using (Sheet("skills"))
        {
            Heading(Symbols.Sparkle, "Skills", "Add tools, languages and other abilities you can discuss in an interview.");
            Lines("Your skills", _form.Skills, "One skill per line", height: 260);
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
            ShowWhatToMend();
            toasts.Show("Some fields need another look", NoticeKind.Error);
            return;
        }

        int revision = _revision;
        _saving = true;
        try
        {
            await workspace.SaveProfileAsync(profile, CancellationToken.None);
            Measure();
            if (_revision == revision)
            {
                _edited = _imported = _editing = false;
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
