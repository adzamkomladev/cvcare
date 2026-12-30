using CvCare.Domain.Common;
using CvCare.Domain.Jobs;
using CvCare.Domain.Practice;
using CvCare.Domain.Tailoring;

namespace CvCare.Domain.Applications;

public enum ApplicationStatus
{
    Draft,
    Applied,
    Interviewing,
    Offer,
    Rejected,
    Withdrawn,
}

/// <summary>A job gone after: the advert, the CV made for it, and where it stands.</summary>
public sealed record JobApplication(
    JobApplicationId Id,
    JobPosting Posting,
    JobBrief Brief,
    TailoredCv Cv,
    ApplicationStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public IReadOnlyList<StatusChange> Changes { get; init; } = [];
    public PracticeSheet? Practice { get; init; }
    public Reminder? Next { get; init; }
    public Submission? Sent { get; init; }
    public bool Closed => Status is ApplicationStatus.Rejected or ApplicationStatus.Withdrawn;
    public string Notes { get; init; } = "";
    public DateOnly? AppliedOn { get; init; }
    public Template? Layout { get; init; }
    public CvDocument? Edition { get; init; }

    public static JobApplication Start(JobPosting posting, JobBrief brief, TailoredCv cv, DateTimeOffset now) =>
        new(JobApplicationId.New(), posting, brief, cv, ApplicationStatus.Draft, now, now)
        {
            Changes = [new(ApplicationStatus.Draft, now)],
        };

    public JobApplication MoveTo(ApplicationStatus status, DateTimeOffset now) =>
        status == Status ? this : this with
        {
            Status = status,
            Changes = [.. Changes, new(status, now)],
            Next = status is ApplicationStatus.Rejected or ApplicationStatus.Withdrawn ? null : Next,
            AppliedOn = status == ApplicationStatus.Applied && AppliedOn is null
                ? DateOnly.FromDateTime(now.LocalDateTime) : AppliedOn,
        };
}
