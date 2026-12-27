using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Ports;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Settings;

/// <summary>What writes the CVs and the key it needs, and where the user's data is.</summary>
public sealed partial class SettingsPage(Workspace workspace, DesktopServices services, ToastState toasts) : SectionPage
{
    private readonly TextEditor _model = new();
    private readonly TextEditor _endpoint = new();
    private Provider _choice;
    private bool _saving;
    private Connection Draft => new(_choice, _model.Value.Trim(), _endpoint.Value.Trim());

    public void Loaded() => Choose(workspace.Preferences.Connection.Provider);

    protected override void Render()
    {
        using (Content("Settings - CV Care"))
        {
            using (Header("Settings", "What writes your CVs, and where your files are."))
            {
            }

            using (Body("settings"))
            {
                Tailoring();
                using (Panel(
                    "Your data",
                    "Saved here, encrypted with your system keyring. Keep that key to restore a backup. Exported files are readable.",
                    Symbols.Folder))
                {
                    Text(services.DataPath).Small().Font(FontId.Monospace).Wrap()
                        .PadX(12).PadY(10).Radius(Colors.Radius).Fill(Colors.Well);
                }
            }
        }
    }

    private void Tailoring()
    {
        using (Panel("Tailoring", "Which AI writes for you, or none at all.", Symbols.Sparkle))
        {
            using (Segmented(label: "Provider").WrapItems().AlignSelf(Align.Start))
            {
                foreach (Provider provider in Enum.GetValues<Provider>())
                {
                    Segment(provider.ToString(), _choice == provider, ChooseCommand(provider), id: (int)provider);
                }
            }

            if (_choice == Provider.Offline)
            {
                Text("Ranks your own words by relevance. No model, key or network request is needed.").Wrap();
            }
            else
            {
                Text("Tailoring sends the advert and relevant profile facts to this provider. "
                    + "Template design sends only your request and style settings.").Muted().Wrap();
                using (Field("Model ID").FillWidth())
                {
                    TextField(_model).MinHeight(36);
                }

                if (Draft.Custom)
                {
                    using (Field("API base URL", null, "Include /v1. Use HTTPS or local loopback.").FillWidth())
                    {
                        TextField(_endpoint).MinHeight(36).OnChange(EndpointCommand);
                    }
                }

                Credentials();
            }

            using (Row(id: "apply").Gap(12).ItemsCenter().WrapItems())
            {
                Button("Apply settings", ApplyCommand, ButtonKind.Primary).Bold().Disabled(_saving || !Draft.Valid);
                Text($"In use now: {workspace.Preferences.Connection.Provider}").Small().Muted();
            }
        }
    }

    [Command]
    private void Choose(Provider provider)
    {
        _choice = provider;
        Connection saved = workspace.Preferences.Connection;
        Connection selected = saved.Provider == provider ? saved : Connection.Default(provider);
        _model.Value = selected.Model;
        _endpoint.Value = selected.Endpoint;
        Endpoint();
    }

    [Command]
    private async void Apply()
    {
        Connection connection = Draft;
        _saving = true;
        try
        {
            if (_choice != Provider.Offline && !string.IsNullOrWhiteSpace(_key.Value))
            {
                services.Providers.Keys(connection).Save(_key.Value);
                Endpoint();
            }

            await workspace.UpdateAsync(p => p with { Connection = connection }, CancellationToken.None);
            toasts.Show("Settings applied", NoticeKind.Success);
        }
        catch (StorageException error)
        {
            toasts.Show(error.Message, NoticeKind.Error);
        }
        finally
        {
            _saving = false;
        }
    }
}
