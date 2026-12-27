using System.Text.Json;

namespace CvCare.Application.Ai;

/// <summary>Enforce our closed schema subset even on servers that ignore response_format.</summary>
internal static class AnswerShape
{
    public static bool Accepts(JsonElement answer, string schema)
    {
        using JsonDocument expected = JsonDocument.Parse(schema);
        return Fits(answer, expected.RootElement);
    }

    private static bool Fits(JsonElement answer, JsonElement shape) => shape.GetProperty("type").GetString() switch
    {
        "object" => answer.ValueKind == JsonValueKind.Object && Fields(answer, shape.GetProperty("properties")),
        "array" => answer.ValueKind == JsonValueKind.Array && answer.GetArrayLength() <= 512
            && answer.EnumerateArray().All(item => Fits(item, shape.GetProperty("items"))),
        "integer" => answer.ValueKind == JsonValueKind.Number && answer.TryGetInt32(out _),
        "string" => answer.ValueKind == JsonValueKind.String && answer.GetString() is { Length: <= 4096 } text
            && (!shape.TryGetProperty("enum", out JsonElement allowed)
                || allowed.EnumerateArray().Any(item => item.ValueEquals(text))),
        _ => false,
    };

    private static bool Fields(JsonElement answer, JsonElement properties)
    {
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        foreach (JsonProperty field in answer.EnumerateObject())
        {
            if (!seen.Add(field.Name) || !properties.TryGetProperty(field.Name, out JsonElement shape)
                || !Fits(field.Value, shape))
            {
                return false;
            }
        }

        return seen.Count == properties.EnumerateObject().Count();
    }
}
