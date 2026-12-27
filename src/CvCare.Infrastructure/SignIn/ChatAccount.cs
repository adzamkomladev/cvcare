using System.ComponentModel;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.Json;
using CvCare.Application.Ai;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.SignIn;

public sealed class ChatAccount(HttpClient http) : IChatAccount
{
    internal const string Resource = "https://api.openai.com/v1";
    private const string Auth = "https://auth.openai.com";
    private const string Token = Auth + "/api/accounts/oauth/token";
    private const string Permission = "chatgpt.tokens.use.direct";
    private static readonly SemaphoreSlim Updates = new(1);
    public bool HasSavedSession => SessionVault.HasSession;

    public async Task<AccountState> SignInAsync(bool signOut, CancellationToken cancellation)
    {
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromMinutes(4));
        CancellationToken token = deadline.Token;
        await Updates.WaitAsync(cancellation);
        try
        {
            Session? existing = SessionVault.Read();
            if (signOut)
            {
                if (existing is not null)
                {
                    await RevokeAsync(existing, token);
                }

                return new AccountState("Signed out", []);
            }

            if (await BrowserGrant.RequestAsync(existing, token) is not { } pending)
            {
                return new AccountState("Sign-in cancelled or callback invalid.", []);
            }

            Grant? grant = await GrantAsync(new()
            {
                ["client_id"] = pending.Client,
                ["code"] = pending.Code,
                ["grant_type"] = "authorization_code",
                ["code_verifier"] = pending.Verifier,
                ["redirect_uri"] = pending.Redirect,
            }, token);
            if (grant is not { IdToken.Length: > 0, AccessToken.Length: > 0, RefreshToken.Length: > 0, ExpiresIn: > 0 }
                || grant.Scope?.Split(' ').Contains(Permission) != true)
            {
                return new AccountState("Check your ChatGPT plan and allow plan usage during sign-in.", []);
            }

            using JsonDocument keys = await GetAsync(Auth + "/.well-known/jwks.json", null, token);
            string? subject = Identity.Validate(grant.IdToken, pending.Client, pending.Nonce,
                keys.RootElement, DateTimeOffset.UtcNow);
            if (string.IsNullOrEmpty(subject))
            {
                return new AccountState("Couldn't verify the selected ChatGPT account.", []);
            }

            if (existing is not null && subject != existing.Subject)
            {
                return new AccountState("Use the saved ChatGPT account or sign out here to switch accounts.", []);
            }

            SessionVault.Save(new Session(pending.Client, subject, grant.AccessToken, grant.RefreshToken,
                DateTimeOffset.UtcNow.AddSeconds(grant.ExpiresIn)));
            using JsonDocument catalog = await GetAsync(Resource + "/models", grant.AccessToken, token);
            string[] models = [.. catalog.RootElement.GetProperty("models").EnumerateArray()
                .Where(m => m.GetProperty("visibility").GetString() == "list")
                .Select(m => m.GetProperty("slug").GetString()).OfType<string>().Take(20)];
            return new AccountState("Connected. Choose a model and apply settings.", models);
        }
        catch (Exception e) when (e is HttpRequestException or IOException or JsonException or StorageException
            or InvalidOperationException or KeyNotFoundException or Win32Exception or OperationCanceledException
            or SocketException or HttpListenerException or PlatformNotSupportedException)
        {
            return new AccountState("Couldn't complete the request. Check the browser, connection and keyring.", []);
        }
        finally
        {
            Updates.Release();
        }
    }

    internal async Task<string?> AccessAsync(CancellationToken cancellation)
    {
        await Updates.WaitAsync(cancellation);
        try
        {
            Session? session = SessionVault.Read();
            if (session is null || session.Expires > DateTimeOffset.UtcNow.AddMinutes(2))
            {
                return session?.Access;
            }

            Grant? renewal = await GrantAsync(new()
            {
                ["client_id"] = session.Client,
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = session.Refresh,
            }, cancellation);
            if (renewal is not { AccessToken.Length: > 0, ExpiresIn: > 0 }
                || renewal.Scope?.Split(' ').Contains(Permission) == false)
            {
                return null;
            }

            SessionVault.Save(session with
            {
                Access = renewal.AccessToken,
                Refresh = renewal.RefreshToken ?? session.Refresh,
                Expires = DateTimeOffset.UtcNow.AddSeconds(renewal.ExpiresIn),
            });
            return renewal.AccessToken;
        }
        finally
        {
            Updates.Release();
        }
    }

    private async Task<Grant?> GrantAsync(Dictionary<string, string> fields, CancellationToken cancellation)
    {
        fields.Add("resource", Resource);
        using FormUrlEncodedContent body = new(fields);
        using HttpResponseMessage result = await http.PostAsync(Token, body, cancellation);
        return result.IsSuccessStatusCode
            ? await result.Content.ReadFromJsonAsync(AuthJson.Default.Grant, cancellation) : null;
    }

    private async Task<JsonDocument> GetAsync(string uri, string? bearer, CancellationToken cancellation)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, uri);
        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        using HttpResponseMessage response = await http.SendAsync(request, cancellation);
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancellation));
    }

    private async Task RevokeAsync(Session session, CancellationToken cancellation)
    {
        using JsonDocument doc = await GetAsync(Auth + "/.well-known/openid-configuration", null, cancellation);
        string? address = doc.RootElement.GetProperty("revocation_endpoint").GetString();
        if (address?.StartsWith(Auth + "/", StringComparison.Ordinal) != true)
        {
            throw new InvalidOperationException();
        }

        using FormUrlEncodedContent body = new(new Dictionary<string, string>
        {
            ["client_id"] = session.Client,
            ["token"] = session.Refresh,
            ["token_type_hint"] = "refresh_token",
        });
        using HttpResponseMessage response = await http.PostAsync(address, body, cancellation);
        response.EnsureSuccessStatusCode();
        SessionVault.Save(null);
    }
}
