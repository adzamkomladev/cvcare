using CvCare.Application.Ports;
using CvCare.Desktop.Components;

namespace CvCare.Desktop.Settings;

/// <summary>The AI's key, and where the user's data is.</summary>
public sealed partial class SettingsPage(IApiKeyStore keys, ToastState toasts, string dataPath) : Page
{
    private readonly TextEditor _key = new();
    private ApiKeySource _source = SourceOf(keys);
    private bool _revealed;

    protected override void Render()
    {
        using (Content("Settings").Pad(24).Gap(16).ScrollY().Scrollbars())
        {
            Text("Settings").Title();
            using (Card(Axis.Column).AsPanel())
            {
                Text("AI").Heading();
                Key();
                Text("Your profile and the advert go to Anthropic when you tailor a CV, and at no other time.")
                    .Small().Muted().Wrap();
            }

            using (Card(Axis.Column).AsPanel())
            {
                Text("Your data").Heading();
                Text("Your profile and applications are kept on this computer, as files you can read and back up.")
                    .Wrap();
                Text(dataPath).Muted().Wrap();
            }
        }
    }

    private void Key()
    {
        Text(_source switch
        {
            ApiKeySource.Environment => "Using the key in ANTHROPIC_API_KEY.",
            ApiKeySource.Saved => "A key is saved in Windows Credential Manager.",
            _ => keys.CanSave
                ? "Add an Anthropic API key to use the AI."
                : "Set ANTHROPIC_API_KEY and open CvCare again to use the AI.",
        }).Wrap();
        if (_source is ApiKeySource.Environment || !keys.CanSave)
        {
            return;
        }

        using (Field("Anthropic API key").FillWidth())
        {
            PasswordField(_key, "", _revealed, RevealCommand);
        }

        using (Row().Gap(12))
        {
            Button("Save key", SaveCommand, ButtonKind.Primary).Disabled(string.IsNullOrWhiteSpace(_key.Value));
            if (_source is ApiKeySource.Saved)
            {
                Button("Delete key", DeleteCommand, ButtonKind.Destructive);
            }
        }
    }

    // Asked once and after a change, not at every render: the answer comes from the system.
    private static ApiKeySource SourceOf(IApiKeyStore keys)
    {
        try
        {
            return keys.Source;
        }
        catch (StorageException)
        {
            return ApiKeySource.None;
        }
    }

    [Command]
    private void Reveal() => _revealed = !_revealed;

    [Command]
    private void Save() => Change(() => keys.Save(_key.Value), "Key saved");

    [Command]
    private void Delete() => Change(keys.Delete, "Key deleted");

    private void Change(Action change, string done)
    {
        try
        {
            change();
            _source = SourceOf(keys);
            _key.Value = "";
            toasts.Show(done, NoticeKind.Success);
        }
        catch (StorageException problem)
        {
            toasts.Show(problem.Message, NoticeKind.Error);
        }
    }
}
