using System.Text.Json;
using CvCare.Application.Ai;
using CvCare.Application.Tailoring.Stages;
using CvCare.Domain.Practice;

namespace CvCare.Application.Practice;

public sealed record InterviewQuestions(IReadOnlyList<PracticeQuestion> Items);
public sealed record Coaching(string Advice, string FollowUp, string Reference, string AnswerExcerpt);
public union CoachResult(InterviewQuestions, Coaching, AiFailure);

/// <summary>One rehearsal. No tools, background calls, provider switching or automatic retries.</summary>
public sealed class CoachSession(IProviders providers)
{
    private static readonly string Questions = Assets.Read("practice-questions.json");
    private static readonly string Review = Assets.Read("practice-review.json");
    private bool _generated;
    public int Remaining { get; private set; } = 4;
    public int Reviews { get; private set; } = 3;
    public bool Busy { get; private set; }

    public async Task<CoachResult> AskAsync(Connection connection, CoachDraft draft, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (Busy || Remaining == 0 || (draft.Review ? Reviews == 0 : _generated) || !draft.Ready
            || !connection.Valid || connection.Provider == Provider.Offline)
        {
            return new AiFailure(AiFailureReason.InvalidRequest, "Check your provider, excerpts and remaining attempts.");
        }

        var sources = draft.Fields.ToDictionary(f => f.Tag, f => new Excerpt(f.Tag, f.Label, f.Text, f.Priority), StringComparer.Ordinal);
        string schema = draft.Review ? Review : Questions;
        string instructions = Assets.Read(draft.Review ? "practice-review.md" : "practice-questions.md");
        ModelRequest request = new(instructions, draft.Input(), schema, Effort.Low, AutomaticEffort: true)
            { SingleAttempt = true };
        Busy = true;
        Remaining--;
        if (draft.Review)
        {
            Reviews--;
        }

        try
        {
            ModelReply reply = await providers.Connect(connection).AskAsync(request, cancellation);
            cancellation.ThrowIfCancellationRequested();
            if (reply is AiFailure problem)
            {
                return problem;
            }

            if (reply is ModelAnswer { Json.Length: <= 16384 } answer)
            {
                JsonElement root = JsonElement.Parse(answer.Json);
                if (AnswerShape.Accepts(root, schema))
                {
                    if (draft.Review)
                    {
                        return Feedback(root, sources);
                    }

                    var result = ReadQuestions(root, sources);
                    _generated = result is InterviewQuestions;
                    return result;
                }
            }
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or ArgumentException)
        {
            return Invalid();
        }
        finally
        {
            Busy = false;
        }

        return Invalid();
    }

    private static CoachResult ReadQuestions(JsonElement reply, Dictionary<string, Excerpt> sources)
    {
        List<PracticeQuestion> set = [];
        foreach (var item in reply.GetProperty("questions").EnumerateArray())
        {
            string question = Read(item, "question");
            if (set.Count >= 5 || Read(item, "topic") != ((Topic)set.Count).ToString()
                || !AnswerReview.IsPrompt(question) || set.Any(q => q.Question == question)
                || Citation(item, sources) is not { } source)
            {
                return Invalid();
            }

            set.Add(new((Topic)set.Count, question, source.Priority!) { Reference = Reference(item, source) });
        }

        return set.Count == 5 ? new InterviewQuestions(set) : Invalid();
    }

    private static CoachResult Feedback(JsonElement reply, Dictionary<string, Excerpt> sources)
    {
        string follow = Read(reply, "followUp");
        string quote = Read(reply, "answerQuote");
        if (Citation(reply, sources) is not { } source || !Span(sources["answer"], quote)
            || !AnswerReview.IsPrompt(follow))
        {
            return Invalid();
        }

        string advice = Read(reply, "signal") switch
        {
            "specific" when AnswerReview.Compare(sources["answer"].Text, source.Priority!).Any() =>
                "Check this detail against the original example before relying on it.",
            "specific" => "This gives the interviewer a specific detail. Explain how it relates to the role.",
            "ownership" => "Separate your part from the team’s work. Name one action you took.",
            "measurement" => "Check the figure, the unit and what changed against the original example.",
            "evidence" => "Which part can you support with a concrete example? Clarify what remains uncertain.",
            _ => "Give the situation and task briefly, then explain your action and its result.",
        };
        return new Coaching(advice, follow, Reference(reply, source), quote);
    }

    private static string Read(JsonElement item, string name) => item.GetProperty(name).GetString()!;

    private static Excerpt? Citation(JsonElement item, Dictionary<string, Excerpt> sources) =>
        sources.TryGetValue(Read(item, "source"), out var field) && field.Priority is not null
            && Span(field, Read(item, "quote")) ? field : null;

    private static bool Span(Excerpt field, string quote) => quote.Length is > 0 and <= 420
        && quote.Any(char.IsLetterOrDigit) && field.Text.Trim().Contains(quote, StringComparison.Ordinal);

    private static string Reference(JsonElement item, Excerpt source) => $"{source.Label} · “{Read(item, "quote")}”";

    private static AiFailure Invalid() => new(AiFailureReason.UnusableAnswer,
        "The reply or its references couldn’t be checked. Continue offline or review the request and try again.");
}
