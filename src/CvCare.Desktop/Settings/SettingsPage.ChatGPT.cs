using CvCare.Application.Ai;
using CvCare.Application.Ports;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Settings;

/// <summary>Signing in to ChatGPT in the browser, in place of a key.</summary>
public sealed partial class SettingsPage
{
    private AccountState? _account;
    private CancellationTokenSource? _signing;
    private bool _session;

    private void ChatGPT()
    {
        if (services.Providers.Account is null)
        {
            Text("ChatGPT sign-in is disabled in the sample app.").Muted().Wrap();
            return;
        }

        if (_signing is not null)
        {
            using (Row().ItemsCenter().Gap(12))
            {
                Spinner(label: "Waiting for ChatGPT");
                Button("Cancel sign-in", CancelCommand);
            }

            return;
        }

        using (Row().WrapItems().Gap(8))
        {
            Button(Symbols.Chat, "Continue with ChatGPT", AuthorizeCommand(false)).MinHeight(36);
            if (_session)
            {
                Badge("Session saved", NoticeKind.Success);
                Button("Sign out", AuthorizeCommand(true), ButtonKind.Link);
            }
            else
            {
                Text("Your browser will open to sign in.").Muted().Small().Wrap();
            }
        }

        if (_account is { } account)
        {
            Text(account.Message).Small().Wrap();
            using (Row().WrapItems().Gap(6))
            {
                foreach (string model in account.Models)
                {
                    Button(model, ModelCommand(model), id: model);
                }
            }
        }
    }

    [Command]
    private void Model(string model) => _model.Value = model;

    [Command]
    private void Cancel() => _signing?.Cancel();

    [Command]
    private async void Authorize(bool remove)
    {
        if (services.Providers.Account is not { } account || _signing is not null)
        {
            return;
        }

        using CancellationTokenSource signing = new();
        _signing = signing;
        try
        {
            _account = await account.SignInAsync(remove, signing.Token);
            _session = account.HasSavedSession;
            if (remove && !_session && workspace.Preferences.Discovery.Plans.Any(p =>
                !p.Paused && p.Hours != 0 && p.Spec.Provider == Provider.ChatGPT))
            {
                await workspace.UpdateAsync(p => p with { Discovery = p.Discovery.PauseAll(Provider.ChatGPT) },
                    CancellationToken.None);
                toasts.Show("ChatGPT searches paused. Resume them in Discover after signing in.", NoticeKind.Info);
            }

            if (_choice == Provider.ChatGPT && _account.Models is [var first, ..])
            {
                _model.Value = first;
            }
        }
        catch (StorageException error)
        {
            toasts.Show(error.Message, NoticeKind.Error);
        }
        catch (OperationCanceledException)
        {
            _account = null;
        }
        finally
        {
            _signing = null;
        }
    }
}
