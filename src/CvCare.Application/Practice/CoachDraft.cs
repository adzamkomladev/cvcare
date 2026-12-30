using CvCare.Application.Tailoring.Stages;
using CvCare.Domain.Practice;

namespace CvCare.Application.Practice;

/// <summary>Only the previewed fields cross the boundary. A source may be shortened or omitted.</summary>
public sealed class Excerpt(string tag, string label, string content, Priority? priority)
{
    private readonly string _original = content;
    public string Tag => tag;
    public string Label => label;
    public string Text { get; set; } = content;
    internal Priority? Priority => priority;
    internal bool Valid => Text.Length <= 2400 && (priority is null || _original.Contains(Text, StringComparison.Ordinal))
        && !Text.Contains('@') && !Text.Contains("://", StringComparison.OrdinalIgnoreCase)
        && !Text.Contains("www.", StringComparison.OrdinalIgnoreCase);
}

public sealed class CoachDraft
{
    public InterviewFocus Focus { get; }
    public IReadOnlyList<Excerpt> Fields { get; }
    public bool Review { get; }
    public bool Ready => Fields.Any(f => f.Priority is not null && !string.IsNullOrWhiteSpace(f.Text))
        && Fields.All(f => f.Valid && (f.Priority is not null || !string.IsNullOrWhiteSpace(f.Text)));

    public CoachDraft(InterviewBrief brief, InterviewFocus focus, PracticeQuestion? question = null, string answer = "")
    {
        Focus = focus;
        Review = question is not null;
        List<Excerpt> fields = [];
        if (question is not null)
        {
            fields.Add(new("question", "Question", Safe(question.Question), null));
            fields.Add(new("answer", "Answer", Safe(answer), null));
        }

        IReadOnlyList<Priority> selected = question is null ? brief.Priorities : [question.Evidence];
        foreach ((int i, Priority priority) in selected.Index())
        {
            void Include(string tag, string label, string? text)
            {
                if (text is not null && Safe(InterviewBrief.Excerpt(text, 420)) is { Length: > 0 } safe)
                {
                    fields.Add(new($"{tag}{i + 1}", label, safe, priority));
                }
            }

            Include("advert", "Advert", priority.Advert);
            Include("cv", priority.Edited ? "CV edit" : "CV", priority.Wording);
            Include("fact", "Original fact", priority.Original?.Text);
        }

        Fields = fields;
    }

    // Avoid forwarding contact details and source links embedded in free text by default.
    private static string Safe(string text) => text.Contains('@') || text.Contains("://", StringComparison.Ordinal)
        || text.Contains("www.", StringComparison.OrdinalIgnoreCase) ? "" : text.Trim();

    internal string Input()
    {
        PromptInput data = new();
        data.Section("focus", Focus.ToString());
        foreach (var field in Fields.Where(f => !string.IsNullOrWhiteSpace(f.Text)))
        {
            // Embedded tags must never impersonate a different source, even in a hostile advert.
            string text = field.Text.Replace("<", "&lt;", StringComparison.Ordinal)
                .Replace(">", "&gt;", StringComparison.Ordinal);
            data.Section(field.Tag, text);
        }

        return data.ToString();
    }
}
