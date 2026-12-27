using System.Reflection;
using System.Text.Json;
using CvCare.Application.Ai;

namespace CvCare.Tests.Architecture;

/// <summary>Checks every answer schema against what structured outputs accept, before the API does.</summary>
public sealed class StageAssetTests
{
    private static readonly Assembly Application = typeof(ILanguageModel).Assembly;

    public static TheoryData<string> Schemas =>
        [.. Application.GetManifestResourceNames().Where(name => name.EndsWith(".json", StringComparison.Ordinal))];

    [Theory]
    [MemberData(nameof(Schemas))]
    public void A_schema_is_closed_and_leaves_nothing_optional(string name)
    {
        using Stream stream = Application.GetManifestResourceStream(name)!;
        using JsonDocument schema = JsonDocument.Parse(stream);

        CheckObjects(schema.RootElement);
    }

    [Theory]
    [MemberData(nameof(Schemas))]
    public void A_schema_has_its_prompt(string name) =>
        Assert.Contains(Path.ChangeExtension(name, ".md"), Application.GetManifestResourceNames());

    private static void CheckObjects(JsonElement schema)
    {
        if (schema.TryGetProperty("items", out JsonElement items))
        {
            CheckObjects(items);
        }

        if (!schema.TryGetProperty("properties", out JsonElement properties))
        {
            return;
        }

        Assert.False(schema.GetProperty("additionalProperties").GetBoolean());
        Assert.Equal(
            properties.EnumerateObject().Select(property => property.Name),
            schema.GetProperty("required").EnumerateArray().Select(property => property.GetString()));
        foreach (JsonProperty property in properties.EnumerateObject())
        {
            CheckObjects(property.Value);
        }
    }
}
