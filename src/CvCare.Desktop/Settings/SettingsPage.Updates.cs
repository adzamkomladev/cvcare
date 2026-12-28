using CvCare.Application.Ports;
using CvCare.Desktop.Updates;

namespace CvCare.Desktop.Settings;

public sealed partial class SettingsPage
{
    internal UpdateCenter Updates { get; } = new(services.Updates);
    private bool _savingUpdates;

    public void Dispose()
    {
        _lookup?.Cancel();
        Updates.Dispose();
    }

    private void UpdateSettings()
    {
        if (!Updates.Enabled)
        {
            return;
        }

        using (Sheet("updates"))
        {
            Heading("App updates", "CV Care can check GitHub at startup and every hour. You choose when to download.");
            Switch("Check automatically", workspace.Preferences.CheckForUpdates, ToggleUpdatesCommand)
                .Disabled(_savingUpdates || workspace.PreferencesProblem is not null);
            using (Row().Gap(10).ItemsCenter().WrapItems())
            {
                Text(Updates.Status).Small().Muted().Wrap().Grow();
                Button("Check for updates", CheckUpdatesCommand).Disabled(Updates.Busy || _savingUpdates);
            }
        }
    }

    [Command]
    private async void CheckUpdates() => await Updates.CheckAsync(Now, manual: true);

    [Command]
    private async void ToggleUpdates()
    {
        _savingUpdates = true;
        try
        {
            bool enabled = !workspace.Preferences.CheckForUpdates;
            await workspace.UpdateAsync(p => p with { CheckForUpdates = enabled }, CancellationToken.None);
            if (enabled)
            {
                await Updates.CheckAsync(Now, manual: false);
            }
            else
            {
                Updates.Cancel();
                Updates.Dismiss();
            }
        }
        catch (StorageException problem)
        {
            toasts.Show(problem.Message, NoticeKind.Error);
        }
        finally
        {
            _savingUpdates = false;
        }
    }
}
