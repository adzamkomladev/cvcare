using CvCare.Application.Ai;
using CvCare.Application.Ports;

namespace CvCare.Desktop.Settings;

/// <summary>What lets the app use the chosen provider: a key, or an account.</summary>
public sealed partial class SettingsPage
{
    private readonly TextEditor _key = new();
    private bool _revealed;
    private ApiKeySource _source;

    private void Credentials()
    {
        if (_choice == Provider.ChatGPT)
        {
            ChatGPT();
        }
        else
        {
            Key();
        }
    }

    private void Key()
    {
        if (_source == ApiKeySource.Environment)
        {
            Text("Using the key in your environment.").Muted();
            return;
        }

        if (!services.Providers.Keys(Draft).CanSave)
        {
            Text("Set the provider's environment key before starting CV Care.").Muted().Wrap();
            return;
        }

        using (Field(Draft.Custom ? "API key (optional)" : "API key", null,
            _source == ApiKeySource.Saved ? "A key is saved. Leave blank to keep it." : "Stored in the system keyring.").FillWidth())
        {
            PasswordField(_key, "", _revealed, RevealCommand);
        }

        if (_source == ApiKeySource.Saved)
        {
            Button("Delete key", DeleteCommand, ButtonKind.Destructive);
        }
    }

    [Command]
    private void Endpoint()
    {
        _key.Value = "";
        _revealed = false;
        try
        {
            _source = _choice is Provider.Offline or Provider.ChatGPT ? ApiKeySource.None : services.Providers.Keys(Draft).Source;
        }
        catch (StorageException error)
        {
            _source = ApiKeySource.None;
            toasts.Show(error.Message, NoticeKind.Error);
        }
    }

    [Command]
    private void Reveal() => _revealed = !_revealed;

    [Command]
    private void Delete()
    {
        try
        {
            services.Providers.Keys(Draft).Delete();
            Endpoint();
        }
        catch (StorageException error)
        {
            toasts.Show(error.Message, NoticeKind.Error);
        }
    }
}
