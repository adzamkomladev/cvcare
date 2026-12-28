using System.Buffers.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CvCare.Application.Ai;
using Microsoft.Extensions.AI;

namespace CvCare.Infrastructure.Chat;

/// <summary>Write both API shapes directly to UTF-8, keeping binary pictures out of large UTF-16 strings.</summary>
[JsonConverter(typeof(MessageContentConverter))]
internal sealed record MessageContent(string Text, IEnumerable<AIContent>? Parts, bool Responses)
{
    public static MessageContent Of(ChatMessage message) =>
        new(message.Text, message.Contents.Any(part => part is DataContent) ? message.Contents : null, false);

    public static MessageContent Of(ModelRequest request) =>
        new(request.Input, request.Pictures.Count > 0 ? ChatModel.Content(request) : null, true);
}

internal sealed class MessageContentConverter : JsonConverter<MessageContent>
{
    public override MessageContent Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        throw new NotSupportedException();

    public override void Write(Utf8JsonWriter writer, MessageContent value, JsonSerializerOptions options)
    {
        if (value.Parts is null)
        {
            writer.WriteStringValue(value.Text);
            return;
        }

        writer.WriteStartArray();
        foreach (AIContent part in value.Parts)
        {
            writer.WriteStartObject();
            if (part is DataContent picture)
            {
                writer.WriteString("type", value.Responses ? "input_image" : "image_url");
                writer.WritePropertyName("image_url");
                if (!value.Responses)
                {
                    writer.WriteStartObject();
                    writer.WritePropertyName("url");
                }

                WritePicture(writer, picture);
                if (!value.Responses)
                {
                    writer.WriteEndObject();
                }
            }
            else
            {
                writer.WriteString("type", value.Responses ? "input_text" : "text");
                writer.WriteString("text", part.ToString());
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WritePicture(Utf8JsonWriter writer, DataContent picture)
    {
        // Every non-final chunk must contain a multiple of three bytes to avoid internal padding.
        Span<byte> buffer = stackalloc byte[4096];
        ReadOnlySpan<byte> data = picture.Data.Span;
        writer.WriteStringValueSegment(System.Text.Encoding.UTF8.GetBytes($"data:{picture.MediaType};base64,"), false);
        do
        {
            int length = Math.Min(data.Length, 3072);
            Base64.EncodeToUtf8(data[..length], buffer, out _, out int written);
            data = data[length..];
            writer.WriteStringValueSegment(buffer[..written], data.IsEmpty);
        } while (!data.IsEmpty);
    }
}
