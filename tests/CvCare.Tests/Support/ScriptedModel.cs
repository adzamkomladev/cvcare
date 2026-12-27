using System.Collections.Concurrent;
using CvCare.Application.Ai;

namespace CvCare.Tests.Support;

/// <summary>A model that says what a test tells it to: the replies to a stage, in order, the last one repeating. A
/// stage is known by a phrase in its instructions.</summary>
internal sealed class ScriptedModel : ILanguageModel
{
    public const string ReadJob = "You read job adverts";
    public const string Match = "You compare a candidate's record";
    public const string WriteRole = "You write the bullet points";
    public const string WriteSummary = "You write the opening summary";
    public const string Repair = "You correct sentences";
    public const string ReadPictures = "You copy text out of pictures";
    public const string DraftProfile = "You sort what someone wrote";

    private readonly Dictionary<string, Queue<ModelReply>> _replies = [];

    public ConcurrentQueue<ModelRequest> Requests { get; } = [];

    /// <summary>Answers for the sample advert and profile in which nothing goes wrong.</summary>
    public static ScriptedModel Working() => new ScriptedModel()
        .On(ReadJob, """
            {"title":"Platform engineer","company":"Globex","requirements":[
              {"text":"Kubernetes","quote":"run Kubernetes in production","names":["Kubernetes"],"importance":"MustHave"},
              {"text":"Terraform","quote":"Terraform is a plus","names":["Terraform"],"importance":"NiceToHave"}]}
            """)
        .On(Match, """
            {"matches":[{"requirementId":"q1","coverage":"Strong","factIds":["a1","s2"]},
                        {"requirementId":"q2","coverage":"None","factIds":[]}]}
            """)
        .On(WriteRole, """{"claims":[]}""")
        .On(WriteSummary, """{"claims":[{"text":"I helped move services to Kubernetes.","factIds":["a1"]}]}""")
        .On(Repair, """{"claims":[]}""")
        .On(ReadPictures, """{"lines":["Platform engineer.","You will run Kubernetes in production.","Terraform is a plus."]}""")
        .On(DraftProfile, """
            {"fullName":"Ada Example","headline":"backend engineer","summary":[],
             "roles":[{"title":"backend engineer","employer":"Globex","location":"",
               "dates":"since March 2021",
               "achievements":["I moved 12 services to Kubernetes"]}],
             "education":[],"skills":["Kubernetes"]}
            """);

    /// <summary>Replaces what a stage is answered with.</summary>
    public ScriptedModel On(string stage, params ReadOnlySpan<ModelReply> replies)
    {
        _replies[stage] = new Queue<ModelReply>([.. replies]);
        return this;
    }

    public ScriptedModel On(string stage, string json) => On(stage, new ModelAnswer(json));

    public int CountOf(string stage) => Requests.Count(request => request.Instructions.Contains(stage));

    public Task<ModelReply> AskAsync(ModelRequest request, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        Requests.Enqueue(request);
        Queue<ModelReply> replies = _replies.First(entry => request.Instructions.Contains(entry.Key)).Value;
        lock (replies)
        {
            return Task.FromResult(replies.Count > 1 ? replies.Dequeue() : replies.Peek());
        }
    }
}
