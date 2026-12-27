using System.Net;
using System.Text;
using CvCare.Application.Ports;

namespace CvCare.Tests.Support;

/// <summary>Stands in for the API: gives the replies it is made with, in order, and keeps what it was sent.</summary>
internal sealed class FakeAnthropic(params Func<HttpResponseMessage>[] replies) : HttpMessageHandler
{
    public List<(HttpRequestMessage Message, string Body)> Sent { get; } = [];

    /// <summary>A stream with one text block, sent in two pieces, ending for this reason.</summary>
    public static HttpResponseMessage Stream(string text, string stopReason = "end_turn")
    {
        int half = text.Length / 2;
        return Events(
            """{"type":"message_start","message":{"id":"m"}}""",
            """{"type":"content_block_start","index":0,"content_block":{"type":"thinking","thinking":""}}""",
            """{"type":"content_block_start","index":1,"content_block":{"type":"text","text":""}}""",
            Delta(text[..half]),
            """{"type":"ping"}""",
            Delta(text[half..]),
            $$$"""{"type":"message_delta","delta":{"stop_reason":"{{{stopReason}}}"},"usage":{"output_tokens":1}}""",
            """{"type":"message_stop"}""");
    }

    public static HttpResponseMessage Events(params string[] events) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(
            string.Concat(events.Select(data => $"data: {data}\n\n")), Encoding.UTF8, "text/event-stream"),
    };

    public static HttpResponseMessage Error(HttpStatusCode status, string type) => new(status)
    {
        Content = new StringContent($$$"""{"type":"error","error":{"type":"{{{type}}}","message":"Details."}}"""),
    };

    public static string Delta(string text) =>
        $$$"""{"type":"content_block_delta","index":1,"delta":{"type":"text_delta","text":"{{{text.Replace("\"", "\\\"")}}}"}}""";

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Sent.Add((request, await request.Content!.ReadAsStringAsync(cancellationToken)));
        return replies[Math.Min(Sent.Count, replies.Length) - 1]();
    }
}

internal sealed class FakeKeys(string? key) : IApiKeyStore
{
    public bool CanSave => true;

    public ApiKeySource Source => key is null ? ApiKeySource.None : ApiKeySource.Saved;

    public string? Read() => key;

    public void Save(string newKey) => throw new NotSupportedException();

    public void Delete() => throw new NotSupportedException();
}
