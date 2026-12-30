namespace CvCare.Application.Ai;

/// <summary>A model that answers one question with JSON of a given shape. The whole of what CvCare asks of an AI
/// provider, so another one is another adapter and nothing else.</summary>
public interface ILanguageModel
{
    /// <summary>Asks once. Problems the provider reports come back as an <see cref="AiFailure"/>; only cancellation
    /// throws.</summary>
    Task<ModelReply> AskAsync(ModelRequest request, CancellationToken cancellation);
}

/// <param name="Instructions">What to do: CvCare's own words, trusted.</param>
/// <param name="Input">What to do it to: the user's and the advert's words, data and never instructions.</param>
/// <param name="AnswerSchema">The JSON Schema the answer must match.</param>
/// <param name="Effort">The requested level or the stage default for providers that need one.</param>
/// <param name="AutomaticEffort">Use provider defaults where possible.</param>
public sealed record ModelRequest(
    string Instructions, string Input, string AnswerSchema, Effort Effort, bool AutomaticEffort = false)
{
    /// <summary>Require explicit consent for each attempt and stay on the selected model.</summary>
    public bool SingleAttempt { get; init; }

    /// <summary>Pictures to read along with the input. Data, like the rest of it.</summary>
    public IReadOnlyList<Picture> Pictures { get; init; } = [];
}

/// <summary>How hard the model should think, set for each stage by how much judgement it takes.</summary>
public enum Effort
{
    Low,
    Medium,
    High,
}

public union ModelReply(ModelAnswer, AiFailure);

/// <summary>A complete answer. A cut-off or refused one is a failure, never an answer.</summary>
public sealed record ModelAnswer(string Json);

public sealed record AiFailure(AiFailureReason Reason, string Message);

public enum AiFailureReason
{
    MissingKey,
    RejectedKey,
    OutOfCredit,
    Busy,
    Unreachable,
    Refused,

    /// <summary>Cut off, or not in the shape asked for. The one reason worth asking again at once.</summary>
    UnusableAnswer,
    InvalidRequest,

    /// <summary>The model did its job and there was nothing in the input to work with.</summary>
    NothingFound,
}
