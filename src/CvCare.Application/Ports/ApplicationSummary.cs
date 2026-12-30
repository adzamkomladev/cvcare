using CvCare.Domain.Applications;
using CvCare.Domain.Common;

namespace CvCare.Application.Ports;

/// <summary>Everything needed by search and the application list, kept inside the authenticated document.</summary>
public sealed record ApplicationSummary(JobApplicationId Id, string Title, string Company, ApplicationStatus Status,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string? Layout, int? Score)
{
    public Outcome? Outcome { get; init; }
    public OutcomeEntry? Entry => Outcome is null ? null : new(Id, Title, Company, Status, Outcome);
    public Reminder? Next { get; init; }
    public string? Vacancy { get; init; }

    public bool Matches(JobApplication job)
    {
        ApplicationSummary expected = From(job);
        return this == (Outcome is null ? expected with { Outcome = null } : expected);
    }

    public static ApplicationSummary From(JobApplication job) => new(job.Id, job.Brief.Title, job.Brief.Company,
        job.Status, job.CreatedAt, job.UpdatedAt, job.Layout?.Name, job.Cv.Score)
        { Next = job.Next, Vacancy = job.Posting.Source?.Identity, Outcome = Outcome.From(job) };
}
