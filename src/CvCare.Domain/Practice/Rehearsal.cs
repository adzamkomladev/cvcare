namespace CvCare.Domain.Practice;

public enum Topic { Requirement, Contribution, Result, Gap, Employer }

public sealed record PracticeQuestion(Topic Topic, string Question, Priority Evidence)
{
    public string? Reference { get; init; }
    public string Label => Topic switch
    {
        Topic.Requirement => "The role",
        Topic.Contribution => "Your contribution",
        Topic.Result => "Results",
        Topic.Gap => "A gap to explore",
        _ => "Your question",
    };
}

public static class Rehearsal
{
    public static PracticeQuestion[] Questions(InterviewBrief brief, InterviewFocus focus)
    {
        Priority need = brief.Priorities.Count > 0 ? brief.Priorities[0] : Priority.AdvertOnly("");
        Priority example = brief.Priorities.FirstOrDefault(p => p.Original is not null) ?? need;
        Priority gap = brief.Priorities.FirstOrDefault(p => p.Original is null)
            ?? (brief.Priorities.Count > 0 ? brief.Priorities[^1] : need);
        string subject = need.Advert.Length == 0 ? "this role" : $"“{InterviewBrief.Excerpt(need.Advert, 90)}”";
        return
        [
            new(Topic.Requirement, focus switch
            {
                InterviewFocus.Technical => $"How would you approach {subject}? Which trade-off would you test first?",
                InterviewFocus.Behavioural => $"When did you face a challenge related to {subject}? What did you do?",
                _ => $"Which experience would you introduce first when asked about {subject}?",
            }, need),
            new(Topic.Contribution, focus switch
            {
                InterviewFocus.Technical => "Which technical decision was yours? What alternatives did you consider?",
                InterviewFocus.Behavioural => "How did you work with others? Which part did you personally handle?",
                _ => "What was your responsibility and what did the rest of the team do?",
            }, example),
            new(Topic.Result, "What changed as a result? How did you measure it and what can you verify?", example),
            new(Topic.Gap, $"What would you still need to learn about {Subject(gap)}? What related experience could help?", gap),
            new(Topic.Employer, "What would you ask the interviewer to understand how this team defines success?", need),
        ];
    }

    private static string Subject(Priority priority) => priority.Advert.Length == 0 ? "the job"
        : $"“{InterviewBrief.Excerpt(priority.Advert, 90)}”";
}
