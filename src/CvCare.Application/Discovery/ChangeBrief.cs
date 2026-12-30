using System.Text.Json;
using CvCare.Application.Ai;
using CvCare.Application.Tailoring.Stages;
using CvCare.Domain.Jobs;

namespace CvCare.Application.Discovery;

public sealed record ChangeField(string Tag, string Label, string Text);
public sealed record ChangeAdvice(string Requirement, string? Earlier, string Term, bool Shared);
public sealed record ChangeNotes(ChangeAdvice[] Items);
public union ChangeResult(ChangeNotes, AiFailure);

/// <summary>The provider may prioritise changed wording and identify terms. Only validated selections reach the UI.</summary>
public sealed class ChangeBrief
{
    private static readonly string Schema = Assets.Read("advert-changes.json");
    private static readonly string Instructions = Assets.Read("advert-changes.md");
    public IReadOnlyList<ChangeField> Fields { get; }
    public bool Ready => Fields.Any(f => f.Tag == "now");

    public ChangeBrief(AdvertCheck check, HashSet<string> terms)
    {
        List<ChangeField> fields = [];
        if (check is { State: < CheckState.Closed, Previous: { } before, Latest: { } read })
        {
            foreach (string line in before.Requirements.Except(read.Requirements).Where(Safe))
            {
                fields.Add(new("before", "Previously", line));
            }
            foreach (string line in read.Requirements.Except(before.Requirements).Where(Safe))
            {
                fields.Add(new("now", "Now", line));
            }
            // Limit CV information to words already present in the changed advert.
            var shared = fields.SelectMany(f => JobTerms.Keywords(f.Text)).Where(terms.Contains)
                .Where(t => t.Length <= 48).Distinct(StringComparer.OrdinalIgnoreCase).Take(16).ToArray();
            if (shared.Length > 0)
            {
                fields.Add(new("terms", "Also in the selected source", string.Join(", ", shared)));
            }
        }
        Fields = fields;
    }

    private static bool Safe(string text) => !text.Contains('@') && !text.Contains("://", StringComparison.Ordinal)
        && !text.Contains("www.", StringComparison.OrdinalIgnoreCase) && !text.Contains('<') && !text.Contains('>')
        && text.Count(char.IsDigit) < 7;

    public async Task<ChangeResult> AskAsync(IProviders providers, Connection connection,
        IReadOnlySet<int> omitted, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var fields = Fields.Where((f, i) => !omitted.Contains(i)).ToArray();
        if (connection.Provider == Provider.Offline || !connection.Valid || !fields.Any(f => f.Tag == "now"))
        {
            return new AiFailure(AiFailureReason.InvalidRequest, "Choose a model and include at least one current requirement.");
        }

        PromptInput input = new();
        foreach (var field in fields)
        {
            input.Section(field.Tag, field.Text);
        }
        ModelRequest request = new(Instructions, input.ToString(), Schema, Effort.Low, AutomaticEffort: true)
            { SingleAttempt = true };
        try
        {
            var reply = await providers.Connect(connection).AskAsync(request, token);
            token.ThrowIfCancellationRequested();
            if (reply is AiFailure problem)
            {
                return problem;
            }
            if (reply is ModelAnswer { Json.Length: <= 8192 } answer)
            {
                JsonElement root = JsonElement.Parse(answer.Json);
                if (AnswerShape.Accepts(root, Schema))
                {
                    return Verify(root.GetProperty("changes"), fields);
                }
            }
        }
        catch (Exception problem) when (problem is JsonException or ArgumentException or InvalidOperationException)
        {
            return Invalid();
        }
        return Invalid();
    }

    private static ChangeResult Verify(JsonElement changes, ChangeField[] fields)
    {
        List<ChangeAdvice> notes = [];
        foreach (var item in changes.EnumerateArray())
        {
            string now = item.GetProperty("now").GetString()!;
            string before = item.GetProperty("before").GetString()!;
            string term = item.GetProperty("term").GetString()!;
            if (notes.Count >= 3 || notes.Any(n => n.Requirement == now)
                || !fields.Any(f => f.Tag == "now" && f.Text == now)
                || term.Length is 0 or > 48 || !JobTerms.Keywords(now).Contains(term, StringComparer.OrdinalIgnoreCase)
                || before.Length > 0 && (!fields.Any(f => f.Tag == "before" && f.Text == before)
                    || !JobTerms.Contains(before, term)))
            {
                return Invalid();
            }
            bool shared = fields.Any(f => f.Tag == "terms" && JobTerms.Contains(f.Text, term));
            notes.Add(new(now, before.Length == 0 ? null : before, term, shared));
        }
        return notes.Count == 0 ? Invalid() : new ChangeNotes([.. notes]);
    }

    private static AiFailure Invalid() => new(AiFailureReason.UnusableAnswer,
        "The response could not be verified. Review the local changes above.");
}
