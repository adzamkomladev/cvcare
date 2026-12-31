using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using CvCare.Application.Ports;
using CvCare.Domain.Jobs;

namespace CvCare.Infrastructure.Import;

/// <summary>A dedicated, credential-free connection. Resolve and filter at connect time, then dial the checked IP.</summary>
public sealed partial class AdvertReader : IAdvertReader
{
    private static readonly IPNetwork[] Excluded =
    [
        .. new[] { "0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8", "169.254.0.0/16",
            "172.16.0.0/12", "192.0.0.0/24", "192.0.2.0/24", "192.88.99.0/24", "192.168.0.0/16",
            "198.18.0.0/15", "198.51.100.0/24", "203.0.113.0/24", "224.0.0.0/3", "2001::/23",
            "2001:db8::/32", "2002::/16", "3fff::/20" }.Select(IPNetwork.Parse),
    ];

    public static bool Public(IPAddress ip)
    {
        IPAddress address = ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;
        return (address.AddressFamily == AddressFamily.InterNetwork || IPNetwork.Parse("2000::/3").Contains(address))
            && !Excluded.Any(range => range.Contains(address));
    }

    public async Task<ReadResult> FetchAsync(string address, CancellationToken cancellation)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out Uri? url) || url.Scheme != "https"
            || !url.IsDefaultPort || url.IsLoopback || url.UserInfo.Length != 0 || !url.Host.Contains('.'))
        {
            return new ReadFailure("Use a public HTTPS job link or paste the advert.");
        }

        using HttpClient client = new(new SocketsHttpHandler
        {
            UseProxy = false,
            UseCookies = false,
            AllowAutoRedirect = false,
            ConnectCallback = ConnectAsync,
            AutomaticDecompression = DecompressionMethods.All,
        })
        { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 1_000_000 };
        try
        {
            using HttpResponseMessage response = await client.GetAsync(url, cancellation);
            if (!response.IsSuccessStatusCode)
            {
                return new ReadFailure("Couldn't read this link. Paste the advert from your browser.")
                {
                    Reason = (int)response.StatusCode switch
                    {
                        >= 300 and < 400 => CheckState.Redirected,
                        401 or 403 or 429 => CheckState.Blocked,
                        404 or 410 => CheckState.Missing,
                        408 or 504 => CheckState.TimedOut,
                        _ => CheckState.Unverified,
                    },
                };
            }

            string? type = response.Content.Headers.ContentType?.MediaType;
            if (type is "text/html" or "text/plain")
            {
                string raw = await response.Content.ReadAsStringAsync(cancellation);
                string[] metadata = [];
                string text = type == "text/html" ? VacancyMarkup.Extract(raw, out metadata) ?? Visible(raw) : raw.Trim();
                if (text.Length is > 0 and <= 60_000)
                {
                    return new SourceText(text) { Metadata = metadata };
                }
            }
        }
        catch (Exception problem) when (!cancellation.IsCancellationRequested &&
            problem is HttpRequestException or IOException or OperationCanceledException
                or RegexMatchTimeoutException or InvalidOperationException)
        {
            if (problem is OperationCanceledException)
            {
                return new ReadFailure("The site timed out.") { Reason = CheckState.TimedOut };
            }
        }

        return new ReadFailure("Couldn't read this link. Paste the advert from your browser.");
    }

    public static string Extract(string html) => VacancyMarkup.Extract(html, out _) ?? Visible(html);
    public static string[] Details(string html)
    {
        VacancyMarkup.Extract(html, out var metadata);
        return metadata;
    }

    internal static string Visible(string html)
    {
        string visible = Hidden().Replace(html, " ");
        string text = WebUtility.HtmlDecode(Tag().Replace(Break().Replace(visible, "\n"), " "));
        return string.Join('\n', text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => string.Join(' ', line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))));
    }

    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken token)
    {
        IPAddress[] addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, token);
        if (addresses.Length == 0 || !addresses.All(Public))
        {
            throw new IOException("Non-public address.");
        }

        Socket socket = new(SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, token);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    [GeneratedRegex(@"<(script|style|head|noscript|svg)\b[^>]*>.*?</\1\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase, 300)]
    private static partial Regex Hidden();

    [GeneratedRegex(@"</?(?:p|div|br|li|h[1-6]|section)\b[^>]*>", RegexOptions.IgnoreCase, 300)]
    private static partial Regex Break();

    [GeneratedRegex("<[^>]*>", RegexOptions.None, 300)]
    private static partial Regex Tag();
}
