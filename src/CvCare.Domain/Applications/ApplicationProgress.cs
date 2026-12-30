using CvCare.Domain.Tailoring;

namespace CvCare.Domain.Applications;

public sealed record StatusChange(ApplicationStatus Status, DateTimeOffset At);

public enum ReminderKind { FollowUp, Interview }

public sealed record Reminder(ReminderKind Kind, DateOnly On)
{
    public bool Due(DateOnly today) => On <= today;

    public string Name => Kind == ReminderKind.FollowUp ? "Follow up" : "Interview";

    public string When(DateOnly today) => (On.DayNumber - today.DayNumber) switch
    {
        < 0 => $"Overdue · {On:d MMM yyyy}",
        0 => "Today",
        1 => "Tomorrow",
        _ => $"{On:d MMM yyyy}",
    };
}

public enum SentVersion { Checked, Edited, Other, Unsure }

/// <summary>A copy of the selected document at confirmation. Later edits replace the working edition only.</summary>
public sealed record Submission(SentVersion Version, CvDocument? Copy, DateTimeOffset Recorded)
{
    public bool Valid => Enum.IsDefined(Version)
        && (Version is SentVersion.Checked or SentVersion.Edited) == (Copy is not null);

    public string Label => Version switch
    {
        SentVersion.Checked => "Checked CV",
        SentVersion.Edited => "Saved edits",
        SentVersion.Other => "Another CV",
        _ => "Unsure",
    };
}
