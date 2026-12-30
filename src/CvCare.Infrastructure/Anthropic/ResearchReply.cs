using System.Text.Json;
using System.Text.Json.Serialization;
using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;

namespace CvCare.Infrastructure.Anthropic;

internal sealed record SearchRequest(string Model, int MaxTokens, string System, Query[] Messages, SearchTool[] Tools);
internal sealed record Query(string Role, string Content);
internal sealed record SearchTool(string Type, string Name, int MaxUses);
internal sealed record SearchUsage(int InputTokens, int OutputTokens, ToolUsage? ServerToolUse);
internal sealed record ToolUsage(int WebSearchRequests);
internal sealed record SearchBlock(string? Type, JsonElement Content, CitationBlock[]? Citations);
internal sealed record CitationBlock(string? Type, string? Url, string? CitedText);
internal sealed record ResultPage(string? Type, string? Url, string? Title);
internal sealed record ResearchReply(SearchBlock[]? Content, string? StopReason, SearchUsage? Usage)
{
    public DiscoveryResult Read()
    {
        Dictionary<string, string> sources = [];
        bool failed = false;
        foreach (var block in Content ?? [])
        {
            if (block?.Type != "web_search_tool_result")
            {
                continue;
            }

            if (block.Content.ValueKind != JsonValueKind.Array)
            {
                failed = true;
                continue;
            }

            foreach (var page in block.Content.Deserialize(ResearchJson.Default.ResultPageArray) ?? [])
            {
                if (page is { Type: "web_search_result", Url: { } url, Title: { } title })
                {
                    sources[url] = Clean(title, 240);
                }
            }
        }

        List<Opportunity> jobs = [];
        HashSet<string> seen = [];
        foreach (var block in Content ?? [])
        {
            foreach (var citation in block?.Citations ?? [])
            {
                if (citation is { Type: "web_search_result_location", Url: { } url, CitedText: { } text }
                    && sources.TryGetValue(url, out string? title))
                {
                    Opportunity job = new(title, url, Clean(text, 600));
                    if (job.Usable && seen.Add(job.Identity) && jobs.Count < 8)
                    {
                        jobs.Add(job);
                    }
                }
            }
        }

        int searches = Usage?.ServerToolUse?.WebSearchRequests ?? 0;
        bool partial = failed || StopReason != "end_turn";
        if (jobs.Count == 0 && (partial || searches == 0))
        {
            return new AiFailure(AiFailureReason.InvalidRequest,
                "Web search didn't complete. Check your Claude model and web search access in Anthropic.");
        }

        return new Findings(jobs, searches, Usage?.InputTokens ?? 0, Usage?.OutputTokens ?? 0, partial);
    }

    private static string Clean(string value, int limit)
    {
        string text = string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length <= limit ? text : text[..(char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit)];
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(SearchRequest))]
[JsonSerializable(typeof(ResearchReply))]
[JsonSerializable(typeof(ResultPage[]))]
internal sealed partial class ResearchJson : JsonSerializerContext;
