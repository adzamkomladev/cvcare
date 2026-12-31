using System.Globalization;
using CvCare.Application.Ports;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    [Command]
    private async void DeleteProfile()
    {
        if (!_deleting)
        {
            _deleting = true;
            return;
        }

        await WriteProfileAsync(null);
    }

    [Command]
    private async void StoreProfile()
    {
        Exchange? conversion = null;
        if (_showRate)
        {
            if (_exchange.Value.ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries) is [var from, var to, var value]
                && decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal factor))
            {
                conversion = new(from, to, factor);
            }
            if (conversion is not { Valid: true })
            {
                _problem = "Use different three-letter currency codes and a positive rate, e.g. GBP USD 1.25.";
                return;
            }
        }

        var basis = CurrentBasis();
        bool link = _linkCv && basis.Source != CvSource.Imported;
        await WriteProfileAsync(new JobPreferences(_editingId ?? Guid.NewGuid(), _profileName.Value.Trim(), [.. _rules])
        {
            Conversion = conversion,
            Basis = link ? basis.Source : null,
            CvId = link ? basis.Id : null,
        });
    }

    private async Task WriteProfileAsync(JobPreferences? next)
    {
        var other = workspace.Preferences.JobProfiles.Where(p => p.Id != _editingId);
        JobPreferences[] profiles = next is null ? [.. other] : [next, .. other];
        if (!JobPreferences.ValidSet(profiles))
        {
            _problem = "Use a unique name of up to 48 characters. You can save up to 20 profiles with 32 conditions each.";
            return;
        }

        _writing = true;
        try
        {
            await workspace.UpdateAsync(p => p with { JobProfiles = profiles }, CancellationToken.None);
            CancelProfile();
            _activeProfile = next?.Id;
            _hideConflicts = false;
            _sharePanel = false;
            _sharedConditions = "";
            _listed = null;
        }
        catch (StorageException problem)
        {
            _problem = problem.Message;
        }
        finally
        {
            _writing = false;
        }
    }
}
