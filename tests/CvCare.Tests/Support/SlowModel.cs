using CvCare.Application.Ai;

namespace CvCare.Tests.Support;

/// <summary>Answers nothing until it is told to go.</summary>
internal sealed class SlowModel : ILanguageModel
{
    private readonly ScriptedModel _answers = ScriptedModel.Working();
    private int _reading;

    public TaskCompletionSource Go { get; set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public IReadOnlyCollection<ModelRequest> Asked => _answers.Requests;
    public int Reading => Volatile.Read(ref _reading);

    public async Task<ModelReply> AskAsync(ModelRequest request, CancellationToken cancellation)
    {
        if (request.Instructions.Contains(ScriptedModel.ReadJob))
        {
            Interlocked.Increment(ref _reading);
        }

        await Go.Task.WaitAsync(cancellation);
        return await _answers.AskAsync(request, cancellation);
    }
}
