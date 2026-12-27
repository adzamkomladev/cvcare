using CvCare.Domain.Common;
using CvCare.Domain.Jobs;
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
    public string Notes { get; init; } = "";
    public DateOnly? AppliedOn { get; init; }
    public Template? Layout { get; init; }
    public CvDocument? Edition { get; init; }

    public static JobApplication Start(JobPosting posting, JobBrief brief, TailoredCv cv, DateTimeOffset now) =>
        new(JobApplicationId.New(), posting, brief, cv, ApplicationStatus.Draft, now, now);

    public JobApplication MoveTo(ApplicationStatus status, DateTimeOffset now) =>
        this with
        {
            Status = status,
            AppliedOn = status == ApplicationStatus.Applied && AppliedOn is null
                ? DateOnly.FromDateTime(now.DateTime) : AppliedOn,
        };
}
