using CvCare.Domain.Applications;
using CvCare.Domain.Common;

namespace CvCare.Application.Ports;

/// <summary>Everything needed by search and the application list, kept inside the authenticated document.</summary>
public sealed record ApplicationSummary(JobApplicationId Id, string Title, string Company, ApplicationStatus Status,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string? Layout, int? Score)
{
    public string? Vacancy { get; init; }

    public static ApplicationSummary From(JobApplication job) => new(job.Id, job.Brief.Title, job.Brief.Company,
        job.Status, job.CreatedAt, job.UpdatedAt, job.Layout?.Name, job.Cv.Score) { Vacancy = job.Posting.Source?.Identity };
}
