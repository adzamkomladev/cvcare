using CvCare.Application.Ai;
using CvCare.Application.Ports;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Settings;

/// <summary>The editor holds only a newly typed value. Changing destinations always clears it.</summary>
public sealed partial class SettingsPage
{
    private readonly TextEditor _key = new();
    private bool _revealed;
    private bool _deleting;
    private ApiKeySource _source;
    private bool _canSave;
    private static string Keyring => OperatingSystem.IsWindows() ? "Windows Credential Manager" : "the system keyring";

    private void Credentials()
    {
        using (Column().Gap(9))
        {
            bool saved = _source == ApiKeySource.Saved;
            using (Row().ItemsCenter().Gap(10).WrapItems())
            {
                Text(Draft.Custom ? "API key (optional)" : "API key").Bold().Grow();
                if (saved)
                {
                    Badge("Key saved", NoticeKind.Success);
                }
                else if (_source == ApiKeySource.Environment && services.Encrypted)
                {
                    Badge("From environment", NoticeKind.Neutral);
                }
            }

            bool sample = !services.Encrypted && !_canSave;
            if (!sample && (_source == ApiKeySource.Environment || !_canSave))
            {
                Text(_source == ApiKeySource.Environment ? "CV Care uses the key set in your environment."
                    : "Set the provider’s environment key before starting CV Care.").Small().Muted().Wrap();
                return;
            }

            bool stacked = Below(900);
            using (Row().Gap(10).ItemsCenter().Direction(stacked ? Axis.Column : Axis.Row))
            {
                using (Column().Share(!stacked).FillWidth(stacked))
                {
                    PasswordField(_key, saved ? "Enter a replacement key" : "Enter your API key",
                        _revealed, RevealCommand, label: "API key").MinHeight(38).FillWidth().Disabled(sample);
                }

                using (Row().Gap(8).FillWidth(stacked))
                {
                    Button(Symbols.Key, "Store key", StoreKeyCommand).MinHeight(36)
                        .Disabled(_saving || !Draft.Valid || string.IsNullOrWhiteSpace(_key.Value));
                    if (saved)
                    {
                        Button("Remove", AskDeleteCommand, ButtonKind.Ghost).TextColor(Colors.Error);
                    }
                }
            }

            Text(sample ? "Key storage is disabled in this sample workspace."
                : Format($"Keys are stored in {Keyring}. Saved keys are never displayed here.")).Small().Muted().Wrap();
        }
    }

    [Command]
    private void Endpoint()
    {
        _key.Value = "";
        _revealed = _deleting = _canSave = false;
        _source = ApiKeySource.None;
        try
        {
            if (_choice == Provider.ChatGPT)
            {
                _session = services.Providers.Account?.HasSavedSession == true;
            }
            else if (_choice != Provider.Offline)
            {
                IApiKeyStore keys = services.Providers.Keys(Draft);
                _canSave = keys.CanSave;
                _source = keys.Source;
            }
        }
        catch (StorageException error)
        {
            toasts.Show(error.Message, NoticeKind.Error);
        }
    }

    [Command]
    private void Reveal() => _revealed = !_revealed;

    [Command]
    private void StoreKey()
    {
        if (SaveKey())
        {
            toasts.Show("API key saved", NoticeKind.Success);
        }
    }

    private bool SaveKey()
    {
        if (!_canSave || !Draft.Valid || string.IsNullOrWhiteSpace(_key.Value))
        {
            return false;
        }

        try
        {
            services.Providers.Keys(Draft).Save(_key.Value.Trim());
            Endpoint();
            return true;
        }
        catch (StorageException error)
        {
            toasts.Show(error.Message, NoticeKind.Error);
            return false;
        }
    }

    [Command]
    private void AskDelete() => _deleting = true;

    [Command]
    private void KeepKey() => _deleting = false;

    [Command]
    private void Delete()
    {
        _deleting = false;
        try
        {
            services.Providers.Keys(Draft).Delete();
            Endpoint();
            toasts.Show("API key removed", NoticeKind.Success);
        }
        catch (StorageException error)
        {
            toasts.Show(error.Message, NoticeKind.Error);
        }
    }
}
