using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Desktop.Components;

namespace CvCare.Desktop.Settings;

/// <summary>Default connection and layout are applied together. Theme and credential actions are immediate.</summary>
public sealed partial class SettingsPage(
    Workspace workspace, DesktopServices services, ToastState toasts, Action<Appearance> wear,
    Action<Connection> applied) : SectionPage, IDisposable
{
    private readonly TextEditor _model = new();
    private readonly TextEditor _endpoint = new();
    private readonly Dictionary<Provider, Connection> _drafts = [];
    private Provider _choice;
    private bool _saving;
    private Connection Draft => new(_choice, _model.Value.Trim(), _endpoint.Value.Trim());

    public void Loaded()
    {
        _openAI = workspace.Preferences.OtherProviders.LastOrDefault(c =>
            c.Provider is Provider.ChatGPT or Provider.OpenAI)?.Provider ?? Provider.ChatGPT;
        Choose(workspace.Preferences.Connection.Provider);
        RefreshLayouts();
    }

    internal void Configure(Provider provider)
    {
        if (provider != _choice)
        {
            Choose(provider);
        }
    }

    protected override void Render()
    {
        using (Content("Settings - CV Care"))
        {
            using (Header("Settings", Below(620) ? "" : "Manage your AI connection, CV defaults and local data."))
            {
                Button("Apply settings", ApplyCommand, ButtonKind.Primary).Bold().MinHeight(36)
                    .Shortcut(Keys.S, KeyModifiers.Ctrl).Disabled(_saving || !Draft.Valid || _signing is not null);
            }

            using (Body("settings", gap: 16))
            {
                using (Sheet("provider", 18))
                {
                    using (Row().ItemsCenter().Gap(10))
                    {
                        Heading("AI provider");
                        Spacer();
                        if (!Below(620))
                        {
                            Text($"In use · {workspace.Preferences.Connection.Provider}").Small().Muted().Ellipsis();
                        }
                    }

                    ProviderPicker();
                }

                LayoutDefaults();
                AppearanceOptions();
                UpdateSettings();
                Storage();
            }
        }

        if (_deleting)
        {
            Confirm("Remove the saved key?", "You’ll need to enter another key to use this connection.",
                "Remove key", DeleteCommand, KeepKeyCommand, kind: ButtonKind.Destructive);
        }
    }

    [Command]
    private void Choose(Provider provider)
    {
        _drafts[_choice] = Draft;
        _choice = provider;
        if (provider is Provider.ChatGPT or Provider.OpenAI)
        {
            _openAI = provider;
        }
        _providers.Selected = Array.IndexOf(Families, provider == Provider.ChatGPT ? Provider.OpenAI : provider);
        Connection selected = _drafts.GetValueOrDefault(provider) ?? workspace.Preferences.ForProvider(provider);
        _model.Value = selected.Model;
        _endpoint.Value = selected.Endpoint;
        RefreshCredentials();
        RefreshProviders();
    }

    [Command]
    private async void Apply()
    {
        Connection connection = Draft;
        if (_saving || !connection.Valid || _signing is not null)
        {
            return;
        }

        _saving = true;
        try
        {
            if (_key.Value.Trim().Length > 0 && !SaveKey())
            {
                return;
            }

            var layout = _layout;
            await workspace.UpdateAsync(p =>
            {
                Preferences next = p.Activate(connection);
                return layout is null ? next : TemplateCatalog.WithDefault(next, layout);
            }, CancellationToken.None);
            if (_layout == layout)
            {
                _layout = null;
            }

            applied(connection);
            RefreshProviders();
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
