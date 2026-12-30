namespace CvCare.Domain.Practice;

/// <summary>Kept only on request. No evidence, provider reply or link back into tailoring.</summary>
public sealed record PracticeSheet(PracticeCopy Copy, InterviewFocus Focus, DateTimeOffset Saved,
    IReadOnlyList<PracticeNote> Notes)
{
    public const int MaximumBytes = 32 * 1024;
    public bool Valid => Enum.IsDefined(Copy) && Enum.IsDefined(Focus) && Notes.Count == 5
        && Notes.All(n => n is not null && n.Question.Length is > 0 and <= 512 && n.Answer.Length <= MaximumBytes);
}

public sealed record PracticeNote(string Question, string Answer, bool Skipped);
