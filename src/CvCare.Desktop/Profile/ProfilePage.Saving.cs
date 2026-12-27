using CvCare.Application.Ports;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Profile;

/// <summary>What happens to edits.</summary>
public sealed partial class ProfilePage
{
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

    [Command]
    private void Touched()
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

        (int revision, string story, string source) = (_revision, _story.Value, _source.Value);
        _saving = true;
        try
        {
            await workspace.SaveProfileAsync(profile, CancellationToken.None);
            Measure();
            if (_revision == revision)
            {
                _edited = _editing = false;
                _review = null;

                // Another description may have been started while this was being saved.
                _source.Value = _source.Value == source ? "" : _source.Value;
                _story.Value = _story.Value == story ? "" : _story.Value;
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
