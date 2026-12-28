using System.Text.Json;
using System.Text.Json.Serialization;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Infrastructure.Storage;

/// <summary>What is on disk: the data, and the version of its shape. A change of shape raises the version and adds a
/// step that brings the old one up to date.</summary>
internal sealed record Document<T>(int Version, T Data)
    where T : class
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ApplicationSummary? Listing { get; init; }
}

internal sealed record ListingHeader(int Version, ApplicationSummary? Listing = null);

/// <summary>An id is a plain string in a file.</summary>
internal sealed class StringIdConverter<TId> : JsonConverter<TId>
    where TId : struct, IStringId<TId>
{
    public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetString() is { Length: > 0 } value ? TId.From(value) : throw new JsonException("An id is empty.");

    public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Value);
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    IgnoreReadOnlyProperties = true,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    Converters =
    [
        typeof(StringIdConverter<FactId>),
        typeof(StringIdConverter<RequirementId>),
        typeof(StringIdConverter<JobApplicationId>),
    ])]
[JsonSerializable(typeof(Document<CareerProfile>))]
[JsonSerializable(typeof(Document<JobApplication>))]
[JsonSerializable(typeof(Document<Preferences>))]
[JsonSerializable(typeof(Document<BackupContents>))]
[JsonSerializable(typeof(ListingHeader))]
internal sealed partial class StorageJson : JsonSerializerContext;
