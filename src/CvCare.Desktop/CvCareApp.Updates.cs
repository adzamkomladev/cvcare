using CvCare.Application.Ports;
using CvCare.Desktop.Look;
using CvCare.Desktop.Updates;

namespace CvCare.Desktop;

public sealed partial class CvCareApp
{
    private UpdateCenter Updates => _settings.Updates;

    private bool AutoCheck => _loaded && Updates.Enabled && _workspace.PreferencesProblem is null
        && _workspace.Preferences.CheckForUpdates;

    private void UpdateNotice()
    {
        if (AutoCheck)
        {
            At(Updates.NextCheck, PollUpdatesCommand);
        }

        if (!Updates.Visible || Updates.Available is not { } update)
        {
            return;
        }

        using (Row(id: "update", role: Role.Status, label: "App update").FillWidth().KeepSize()
            .ItemsCenter().Gap(10).PadX(16).PadY(8).Fill(Colors.App<Shades>().AccentSoft))
        {
            Text($"CV Care v{update.Version} is available").Small().Bold().Wrap().Grow();
            Button("View update", ReviewUpdateCommand).Disabled(Updates.Busy);
            Button(Icons.Close, LaterCommand, ButtonKind.Ghost, label: "Dismiss update").Tooltip("Dismiss until next launch");
        }
    }

    private void UpdateDialog()
    {
        if (!Updates.Reviewing || Updates.Available is not { } update)
        {
            return;
        }

        (string package, string action, string steps) = update.Kind switch
        {
            PackageKind.WindowsInstaller => ("Windows installer", "Open installer", "Follow the Windows installer prompts."),
            PackageKind.MacDiskImage => ("macOS disk image", "Open disk image", "Drag CV Care into Applications and replace the old copy."),
            PackageKind.DebianPackage => ("Debian package", "Open package", "Install the package with your software manager."),
            _ => ("Linux archive", "Open archive", "Extract the archive to a new folder and launch CV Care from there."),
        };

        using (Dialog(label: "App update").OnDismiss(CloseUpdateCommand))
        {
            DialogTitle($"Update to CV Care v{update.Version}");
            Text($"Installed {Brand.Version}  ·  {package}  ·  {update.Bytes / 1_000_000d:0.#} MB").Small().Muted().Wrap();
            if (Updates.Busy)
            {
                if (Updates.Ready is null)
                {
                    Text($"Downloading… {Updates.Percent}%");
                    Progress(Updates.Percent / 100f, label: "Download progress").FillWidth();
                }
                else
                {
                    Text("Verifying and opening…");
                }

                Button("Cancel", CloseUpdateCommand);
                return;
            }

            if (Updates.Error is { } error)
            {
                Banner(NoticeKind.Error, error);
            }

            if (Updates.Ready is not null)
            {
                Text($"Download verified. Save your work and close CV Care after opening the file. {steps}").Wrap();
                Button("Copy file path", CopyUpdatePathCommand, ButtonKind.Link);
            }
            else
            {
                Text("CV Care will download the file from GitHub and verify its checksum. You choose when to open it.").Wrap();
            }

            using (Row().Gap(8).WrapItems().Justify(Justify.End))
            {
                Button("Later", LaterCommand);
                Button(Updates.Ready is null ? "Download update" : action, ProceedCommand, ButtonKind.Primary);
            }
        }
    }

    [Command]
    private async void PollUpdates()
    {
        if (AutoCheck)
        {
            await Updates.CheckAsync(Now, manual: false);
        }
    }

    [Command]
    private void ReviewUpdate() => Updates.Reviewing = true;

    [Command]
    private async void Proceed() => await Updates.ProceedAsync();

    [Command]
    private void Later() => Updates.Dismiss();

    [Command]
    private void CloseUpdate()
    {
        Updates.Cancel();
        Updates.Reviewing = false;
    }

    [Command]
    private void CopyUpdatePath()
    {
        if (Updates.Ready is { } file)
        {
            SetClipboard(file.Path);
            _toasts.Show("File path copied", NoticeKind.Success);
        }
    }
}
