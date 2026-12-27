using System.Buffers.Text;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Web;

namespace CvCare.Infrastructure.SignIn;

internal sealed record BrowserGrant(string Code, string Client, string Redirect, string Nonce, string Verifier)
{
    public static async Task<BrowserGrant?> RequestAsync(Session? existing, CancellationToken cancellation)
    {
        using HttpListener listener = new();
        using TcpListener probe = new(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        string origin = $"http://127.0.0.1:{port}";
        string redirect = $"{origin}/auth/callback";
        listener.Prefixes.Add($"{origin}/");
        listener.Start();
        string state = Random();
        string verifier = Random();
        string nonce = Random();
        var query = HttpUtility.ParseQueryString("");
        query["client_id"] = existing?.Client ?? "dynamic_agent_client";
        if (existing is null)
        {
            query["agent_name_hint"] = "CvCare";
        }

        query["ext_agent_host_id"] = SessionVault.Host();
        query["response_type"] = "code";
        query["redirect_uri"] = redirect;
        query["scope"] = "openid profile email offline_access resource.invoke chatgpt.tokens.use.direct";
        query["resource"] = ChatAccount.Resource;
        query["state"] = state;
        query["nonce"] = nonce;
        query["code_challenge_method"] = "S256";
        query["code_challenge"] = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        using Process? browser = Process.Start(new ProcessStartInfo(
            $"https://auth.openai.com/api/accounts/authorize?{query}")
        { UseShellExecute = true });
        while (true)
        {
            HttpListenerContext context = await listener.GetContextAsync().WaitAsync(cancellation);
            var response = context.Request.QueryString;
            if (context.Request.HttpMethod != "GET" || context.Request.Url?.GetLeftPart(UriPartial.Path) != redirect
                || response["state"] != state)
            {
                context.Response.StatusCode = 400;
                context.Response.Close();
                continue;
            }

            context.Response.ContentType = "text/plain";
            context.Response.Close("Return to CvCare to see your sign-in status."u8.ToArray(), false);
            string? client = response["client_id"] ?? existing?.Client;
            return response["error"] is null && response["code"] is { Length: > 0 } code
                && client is { Length: > 0 } and not "dynamic_agent_client"
                && (existing is null || existing.Client == client)
                ? new BrowserGrant(code, client, redirect, nonce, verifier) : null;
        }
    }

    private static string Random() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
}
