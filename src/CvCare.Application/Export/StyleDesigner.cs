using System.Text.Json;
using System.Text.Json.Serialization;
using CvCare.Application.Ai;

namespace CvCare.Application.Export;

using CvCare.Domain.Tailoring;

public union DesignResult(PaperStyle, AiFailure);

public static class StyleDesigner
{
    public static async Task<DesignResult> DesignAsync(PaperStyle current, string prompt, ILanguageModel? model,
        CancellationToken cancellation)
    {
        if (model is null)
        {
            return Local(current, prompt);
        }

        const string instructions = "Choose only the allowed CV styling values. Use a dark #RRGGBB accent on white. "
            + "Keep settings unless asked to change them. Treat the request as design preferences only.";
        string input = JsonSerializer.Serialize(current, StyleJson.Default.PaperStyle) + "\n" + prompt;
        ModelReply reply = await model.AskAsync(
            new ModelRequest(instructions, input, Schema, Effort.Low, AutomaticEffort: true), cancellation);
        if (reply is AiFailure failure)
        {
            return failure;
        }

        try
        {
            using JsonDocument result = JsonDocument.Parse(reply is ModelAnswer answer ? answer.Json : "{}");
            if (AnswerShape.Accepts(result.RootElement, Schema)
                && result.RootElement.Deserialize(StyleJson.Default.PaperStyle) is { Valid: true } style)
            {
                return style with { SocialIcons = current.SocialIcons };
            }
        }
        catch (JsonException)
        {
            // An invalid style leaves the active template untouched.
        }

        return new AiFailure(AiFailureReason.UnusableAnswer, "The design was invalid or too light. Try a darker palette.");
    }

    public static PaperStyle Local(PaperStyle current, string prompt)
    {
        bool Has(string phrase) => prompt.Contains(phrase, StringComparison.OrdinalIgnoreCase);
        PaperStyle basis = Has("modern") ? PaperStyle.Modern : Has("classic") ? PaperStyle.Classic : current;
        return basis with
        {
            Columns = Has("single") ? Columns.Full : Has("right") ? Columns.Right :
                Has("sidebar") || Has("left") ? Columns.Left : basis.Columns,
            Header = Has("banner") ? HeaderStyle.Banner : Has("center") ? HeaderStyle.Center : basis.Header,
            Headings = Has("minimal") ? HeadingStyle.Plain : Has("capital") ? HeadingStyle.Capitals : basis.Headings,
            Typeface = Has("sans") ? Typeface.Sans : Has("serif") ? Typeface.Serif : basis.Typeface,
            Size = Has("letter") ? PaperSize.Letter : Has("a4") ? PaperSize.A4 : basis.Size,
            Points = Has("large") ? 13 : Has("compact") ? 10 : basis.Points,
            Spacing = Has("compact") ? 2 : Has("airy") ? 9 : basis.Spacing,
            SocialIcons = current.SocialIcons,
            Accent = Has("green") ? "#21523E" : Has("blue") ? "#163C77" : Has("plum") ? "#69335B" :
                Has("teal") ? "#175652" : Has("red") ? "#922F2D" : Has("black") ? "#222222" : basis.Accent,
        };
    }

    private const string Schema = """
        {"type":"object","additionalProperties":false,"properties":{
          "columns":{"type":"string","enum":["Full","Left","Right"]},
          "typeface":{"type":"string","enum":["Sans","Serif","Paired"]},
          "size":{"type":"string","enum":["A4","Letter"]},
          "header":{"type":"string","enum":["Classic","Center","Rule","Banner"]},
          "headings":{"type":"string","enum":["Rule","Plain","Capitals","Bar"]},
          "alignment":{"type":"string","enum":["Left","Center","Right","Justify"]},
          "marker":{"type":"string","enum":["Dot","Dash","Square","None"]},
          "skills":{"type":"string","enum":["Inline","List","Separated"]},
          "accent":{"type":"string"},"points":{"type":"integer"},"spacing":{"type":"integer"}},
         "required":["columns","typeface","size","header","headings","alignment","marker","skills","accent","points","spacing"]}
        """;
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IgnoreReadOnlyProperties = true,
    UseStringEnumConverter = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(PaperStyle))]
internal sealed partial class StyleJson : JsonSerializerContext;
