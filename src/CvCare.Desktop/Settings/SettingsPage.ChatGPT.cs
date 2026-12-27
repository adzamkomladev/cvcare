using CvCare.Application.Ai;

namespace CvCare.Desktop.Settings;

/// <summary>Signing in to ChatGPT in the browser, in place of a key.</summary>
public sealed partial class SettingsPage
{
    private AccountState? _account;
    private CancellationTokenSource? _signing;

    private void ChatGPT()
    {
        if (services.Providers.Account is null)
        {
            Text("ChatGPT sign-in is disabled in the sample app.").Muted().Wrap();
            return;
        }

        if (_signing is not null)
        {
            Button("Cancel sign-in", CancelCommand);
            return;
        }

        using (Row().WrapItems().Gap(8))
        {
            Button("Continue with ChatGPT", AuthorizeCommand(false));
            Button("Sign out", AuthorizeCommand(true), ButtonKind.Link);
        }

        if (_account is { } account)
        {
            Text(account.Message).Wrap();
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
            if (_choice == Provider.ChatGPT && _account.Models is [var first, ..])
            {
                _model.Value = first;
            }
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
