using System.Text.Json;
using System.Text.Json.Serialization;
using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;

namespace CvCare.Infrastructure.SignIn;

internal sealed record WebRequest(string Model, string Instructions, Input[] Input, bool Store, bool Stream,
    WebTool[] Tools, int? MaxToolCalls, string[]? Include);
internal sealed record WebTool(string Type);
internal sealed record WebEvent(string? Type, WebReply? Response, WebError? Error, string? Code, WebItem? Item);
internal sealed record WebError(string? Code);
internal sealed record WebUsage(int InputTokens, int OutputTokens);
internal sealed record SearchAction(string? Type, WebSource[]? Sources, string? Url);
internal sealed record WebSource(string? Url);
internal sealed record WebItem(string? Type, string? Status, SearchAction? Action, JsonElement Content);
internal sealed record WebPart(string? Type, string? Text, Annotation[]? Annotations);
internal sealed record Annotation(string? Type, string? Url, string? Title, int? StartIndex, int? EndIndex);

internal sealed record WebReply(string? Status, WebItem[]? Output, WebUsage? Usage, WebError? Error)
{
    public DiscoveryResult Read()
    {
        var calls = (Output ?? []).Where(item => item is { Type: "web_search_call", Status: "completed" }).ToArray();
        if (calls.Length == 0)
        {
            return new AiFailure(AiFailureReason.UnusableAnswer, "No web search completed. Check model and plan support.");
        }

        // Some plans return only inline citations. If the search supplied its sources, require a match too.
        bool hasList = calls.Any(item => item.Action?.Sources is { Length: > 0 });
        HashSet<string> sources = [];
        foreach (var item in calls)
        {
            foreach (var source in item.Action?.Sources ?? [])
            {
                if (source?.Url is { } address)
                {
                    sources.Add(Opportunity.IdentityFor(address));
                }
            }

            if (item.Action?.Url is { } url && item.Action.Type == "open_page")
            {
                sources.Add(Opportunity.IdentityFor(url));
            }
        }

        List<Opportunity> jobs = [];
        HashSet<string> seen = [];
        bool partial = Output!.Any(item => item is { Type: "web_search_call", Status: not "completed" });
        foreach (var item in Output!)
        {
            if (item?.Type != "message" || item.Content.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var part in item.Content.Deserialize(WebJson.Default.WebPartArray) ?? [])
            {
                if (part is not { Type: "output_text", Text: { Length: > 0 and <= 1_000_000 } text })
                {
                    continue;
                }

                foreach (var citation in part.Annotations ?? [])
                {
                    if (citation is not { Type: "url_citation", Title: { } title, Url: { } url,
                        StartIndex: >= 0 and int start, EndIndex: int end } || end <= start || end > text.Length
                        || hasList && !sources.Contains(Opportunity.IdentityFor(url)))
                    {
                        partial = true;
                        continue;
                    }

                    // A Responses citation marks a link, not a verbatim quotation. Keep just its own line.
                    var before = text.AsSpan(0, start).TrimEnd(' ');
                    string line = before[(before.LastIndexOf('\n') + 1)..].Trim().ToString();
                    Opportunity job = new(title.Trim(), url, line.Length is > 0 and <= 600 ? line : title.Trim())
                    {
                        IsSummary = true,
                    };
                    if (!job.Usable)
                    {
                        partial = true;
                    }
                    else if (seen.Add(job.Identity) && jobs.Count < 8)
                    {
                        jobs.Add(job);
                    }
                }
            }
        }

        if (partial && jobs.Count == 0)
        {
            return new AiFailure(AiFailureReason.UnusableAnswer, "No usable vacancy citations were returned.");
        }

        return new Findings(jobs, calls.Length, Usage?.InputTokens ?? 0, Usage?.OutputTokens ?? 0, partial);
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(WebRequest))]
[JsonSerializable(typeof(WebEvent))]
[JsonSerializable(typeof(WebPart[]))]
internal sealed partial class WebJson : JsonSerializerContext;
