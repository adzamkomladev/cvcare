using System.Text.Json;
using CvCare.Application.Ai;
using CvCare.Application.Tailoring.Stages;
using CvCare.Domain.Jobs;

namespace CvCare.Application.Discovery;

public sealed record ReviewExcerpt(int Job, string Tag, string Label, string Text, bool Optional, string Question);
public sealed record ReviewNotes(ReviewExcerpt[] Priorities);
public union ShortlistResult(ReviewNotes, AiFailure);

/// <summary>A provider can order selected excerpts, never write recommendations or change local decisions.</summary>
public sealed class ShortlistReview
{
    private static readonly string Schema = Assets.Read("shortlist-review.json");
    private static readonly string Instructions = Assets.Read("shortlist-review.md");
    public JobAssessment[] Jobs { get; }
    public IReadOnlyList<ReviewExcerpt> Fields { get; }

    public ShortlistReview(JobAssessment[] jobs, Func<RequirementReview, string?> supportingLine)
    {
        Jobs = jobs;
        List<ReviewExcerpt> fields = [];
        foreach (var (i, fit) in jobs.Index())
        {
            void Add(string type, string label, string? text, string question, bool optional = false)
            {
                if (text is not { Length: > 0 and <= 240 } || text.Any(char.IsControl) || text.Contains('@')
                    || text.Contains("://", StringComparison.Ordinal) || text.Contains("www.", StringComparison.OrdinalIgnoreCase)
                    || text.Contains('<') || text.Contains('>') || text.Count(char.IsDigit) >= 7
                    || fields.Any(f => f.Job == i && f.Text == text.Trim()))
                {
                    return;
                }
                string tag = $"job{i + 1}{type}{fields.Count(f => f.Job == i) + 1}";
                fields.Add(new(i, tag, label, text.Trim(), optional, question));
            }

            Add("role", "Job title", fit.Job.Title, "Is this still the role you want?");
            if (fit.Checked)
            {
                foreach (var item in fit.Requirements.Where(r => !r.Ignored).Take(4))
                {
                    Add("requirement", "Requirement", item.Quote, "Which example demonstrates this requirement?");
                }
                foreach (var item in (fit.Job.Conditions?.Evidence ?? []).Where(d => d.Field != JobField.Role).Take(3))
                {
                    Add("advert", "Advert", item.Quote, "Does the employer still offer these terms?");
                }
                foreach (var item in fit.Requirements.Where(r => r.InCv && !r.Ignored).Take(2))
                {
                    Add("evidence", "Selected CV or profile", supportingLine(item), "Does this example support the requirement?", true);
                }
            }
            foreach (var item in fit.Conditions.OrderByDescending(c => c.Result != Verdict.Meets).Take(3))
            {
                Add("preference", "Your preference", item.Rule.Description, "Can the employer confirm this condition?", true);
            }
        }
        Fields = fields;
    }

    public bool Ready(IReadOnlySet<int> omitted) => Jobs.Length is >= 1 and <= 4 &&
        Fields.Where((f, i) => !omitted.Contains(i) && !f.Optional).DistinctBy(f => f.Job).Count() == Jobs.Length;

    public async Task<ShortlistResult> AskAsync(IProviders providers, Connection connection, IReadOnlySet<int> omitted,
        DateOnly today, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (connection.Provider == Provider.Offline || !connection.Valid || !Ready(omitted))
        {
            return new AiFailure(AiFailureReason.InvalidRequest, "Choose a model and include a job detail for every role.");
        }
        var fields = Fields.Where((f, i) => !omitted.Contains(i)).ToArray();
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
                    return Verify(root.GetProperty("priorities"), fields, today);
                }
            }
        }
        catch (Exception problem) when (problem is JsonException or ArgumentException or InvalidOperationException)
        {
            return Invalid();
        }
        return Invalid();
    }

    private ShortlistResult Verify(JsonElement items, ReviewExcerpt[] fields, DateOnly today)
    {
        if (items.GetArrayLength() != Jobs.Length)
        {
            return Invalid();
        }
        List<ReviewExcerpt> priorities = [];
        foreach (var item in items.EnumerateArray())
        {
            var tag = item.GetProperty("source").GetString();
            var quote = item.GetProperty("quote").GetString();
            var field = fields.FirstOrDefault(f => f.Tag == tag && f.Text == quote);
            if (field is null || priorities.Any(p => p.Job == field.Job))
            {
                return Invalid();
            }
            priorities.Add(field);
        }
        return new ReviewNotes([.. priorities
            .OrderBy(p => Jobs[p.Job].Closed || AdvertCheck.WarnOn(Jobs[p.Job].Job, today) < today)
            .ThenBy(p => Jobs[p.Job].Conflicts)]);
    }

    private static AiFailure Invalid() => new(AiFailureReason.UnusableAnswer,
        "The review could not be verified. Your local assessment is still available.");
}
