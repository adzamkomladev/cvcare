using System.Text.Json;
using CvCare.Application.Ai;
using CvCare.Application.Ports;
using Microsoft.Extensions.AI;

namespace CvCare.Infrastructure.Chat;

/// <summary>Each stage gets an independent chat with its own closed response schema.</summary>
public sealed class ChatModel(IChatClient client, string model) : ILanguageModel
{
    public async Task<ModelReply> AskAsync(ModelRequest request, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        using JsonDocument schema = JsonDocument.Parse(request.AnswerSchema);
        ChatOptions options = new()
        {
            ModelId = model,
            Reasoning = request.AutomaticEffort ? null : new ReasoningOptions
            {
                Effort = request.Effort switch
                {
                    Effort.Low => ReasoningEffort.Low,
                    Effort.Medium => ReasoningEffort.Medium,
                    Effort.High => ReasoningEffort.High,
                    _ => throw new ArgumentOutOfRangeException(nameof(request)),
                },
            },
            ResponseFormat = ChatResponseFormat.ForJsonSchema(schema.RootElement, "cvcare"),
        };
        try
        {
            ChatResponse response = await client.GetResponseAsync(
                [new(ChatRole.System, request.Instructions), new(ChatRole.User, request.Input)], options, deadline.Token);
            if (response.RawRepresentation is AiFailure failure)
            {
                return failure;
            }

            return response.FinishReason == ChatFinishReason.Stop && !string.IsNullOrWhiteSpace(response.Text)
                ? new ModelAnswer(response.Text) : new AiFailure(AiFailureReason.UnusableAnswer,
                    "The response was incomplete. Try again or choose another model.");
        }
        catch (StorageException)
        {
            return new AiFailure(AiFailureReason.MissingKey, "The credential store couldn't be read.");
        }
        catch (JsonException)
        {
            return new AiFailure(AiFailureReason.UnusableAnswer, "The provider returned an unreadable answer.");
        }
        catch (Exception problem) when (!cancellation.IsCancellationRequested
            && problem is HttpRequestException or IOException or OperationCanceledException)
        {
            return new AiFailure(AiFailureReason.Unreachable, "Couldn't reach the model. Check the endpoint and try again.");
        }
    }
}
