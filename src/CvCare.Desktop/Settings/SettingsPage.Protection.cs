using CvCare.Application.Ports;

namespace CvCare.Desktop.Settings;

public sealed partial class SettingsPage
{
    private readonly TextEditor _passphrase = new();
    private bool _protecting;
    private bool _visible;
    private string? _recovered;

    internal string ProtectionStatus => services.Documents switch
    {
        null => "Sample data",
        _ when workspace.HistoryLoading => "Checking files",
        _ when workspace.Unreadable > 0 => "Check files",
        { LegacyCount: > 0 } => "Unencrypted files",
        { ProtectedCount: > 0 } => "Encrypted",
        _ => "No saved files",
    };

    private void Protection(ILocalDocuments documents)
    {
        if (workspace.HistoryLoading)
        {
            Spinner(label: "Checking saved documents");
            return;
        }

        Text($"{documents.ProtectedCount} encrypted · {documents.LegacyCount} unencrypted · {workspace.Unreadable} read problems")
            .Small().Wrap();
        if (documents.LegacyCount > 0)
        {
            Button("Encrypt existing files", EncryptCommand).Disabled(_protecting);
        }

        Rule();
        Heading("Encrypted backup", "Includes your saved profile, drafts, settings and applications. Keys stay on this device.");
        Text("Use at least 16 characters. Keep the passphrase safe. Recovery creates a separate folder beside the backup.")
            .Small().Muted().Wrap();
        PasswordField(_passphrase, "Backup passphrase", _visible, ShowPassphraseCommand, label: "Backup passphrase")
            .MinHeight(38).FillWidth().Disabled(_protecting);
        using (Row().Gap(10).WrapItems())
        {
            Button("Create backup", BackupCommand(false)).Disabled(
                _protecting || workspace.Unreadable > 0 || _passphrase.Value.Trim().Length < 16);
            Button("Recover a copy", BackupCommand(true)).Disabled(_protecting || _passphrase.Value.Length == 0);
        }

        if (_recovered is not null)
        {
            Text($"Recovered to {_recovered}. Set CVCARE_DATA to this folder before starting CV Care to open it.")
                .Small().Wrap();
            Button("Copy recovery path", CopyRecoveryCommand);
        }
    }

    [Command]
    private void ShowPassphrase() => _visible = !_visible;

    [Command]
    private void CopyRecovery() => SetClipboard(_recovered!);

    [Command]
    private async void Encrypt()
    {
        if (_protecting || services.Documents is not { } documents)
        {
            return;
        }

        _protecting = true;
        try
        {
            await workspace.EncryptAsync(documents, CancellationToken.None);
            toasts.Show("Readable files encrypted", NoticeKind.Success);
        }
        catch (StorageException problem)
        {
            toasts.Show(problem.Message, NoticeKind.Error);
        }
        finally
        {
            _protecting = false;
        }
    }

    [Command]
    private async void Backup(bool recover)
    {
        if (_protecting || services.Documents is not { } documents)
        {
            return;
        }

        _protecting = true;
        _visible = false;
        try
        {
            FileDialogResult answer = await ShowFileDialog(new FileDialog
            {
                Kind = recover ? FileDialogKind.Open : FileDialogKind.Save,
                FileName = recover ? "" : "CV Care.cvcare",
                Filters = [new FileFilter("CV Care backup", "cvcare")],
            });
            if (answer.Path is not { } path)
            {
                return;
            }

            string password = _passphrase.Value;
            _passphrase.Value = "";
            if (recover)
            {
                _recovered = await documents.RecoverAsync(path, password, CancellationToken.None);
                toasts.Show("Recovered a separate copy", NoticeKind.Success);
            }
            else
            {
                await workspace.BackupAsync(documents, path, password, CancellationToken.None);
                toasts.Show("Encrypted backup created", NoticeKind.Success);
            }
        }
        catch (StorageException problem)
        {
            toasts.Show(problem.Message, NoticeKind.Error);
        }
        finally
        {
            _protecting = false;
        }
    }
}
