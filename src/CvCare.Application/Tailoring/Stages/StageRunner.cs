using System.Text.Json;
using CvCare.Application.Ai;

namespace CvCare.Application.Tailoring.Stages;

internal union StageResult<T>(StageOutput<T>, AiFailure);

internal sealed record StageOutput<T>(T Value);

/// <summary>Puts a stage's question to the model and reads the answer, asking once more if it can't be used.</summary>
internal sealed class StageRunner(ILanguageModel model, TailoringOptions options)
{
    private const int Attempts = 2;
    public TailoringOptions Options => options;

    public async Task<StageResult<TAnswer>> RunAsync<TAnswer>(
        Stage<TAnswer> stage, PromptInput input, CancellationToken cancellation, IReadOnlyList<Picture>? pictures = null)
    {
        string instructions = stage.Instructions;
        if (stage.Name is "write-role" or "write-summary")
        {
            instructions += "\n" + options.Length(stage.Name == "write-summary");
        }

        ModelRequest request = new(instructions, input.ToString(), stage.Schema,
            options.Effort ?? stage.Effort, AutomaticEffort: options.Effort is null)
        { Pictures = pictures ?? [] };
        AiFailure failure = Unusable();
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            StageResult<TAnswer> result = await model.AskAsync(request, cancellation) switch
            {
                ModelAnswer answer => Read(stage, answer),
                AiFailure problem => problem,
            };
            if (result is not AiFailure { Reason: AiFailureReason.UnusableAnswer } unusable)
            {
                return result;
            }

            failure = unusable;
        }

        return failure;
    }

    private static StageResult<TAnswer> Read<TAnswer>(Stage<TAnswer> stage, ModelAnswer answer)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(answer.Json);
            return AnswerShape.Accepts(document.RootElement, stage.Schema)
                && document.RootElement.Deserialize(stage.Answer) is { } value
                ? new StageOutput<TAnswer>(value)
                : Unusable();
        }
        catch (JsonException)
        {
            return Unusable();
        }
    }

    private static AiFailure Unusable() =>
        new(AiFailureReason.UnusableAnswer, "The AI's answer couldn't be used. Try again.");
}
