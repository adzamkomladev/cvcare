using CvCare.Application.Ai;
using CvCare.Domain.Jobs;

namespace CvCare.Application.Tailoring;

/// <summary>A single run's last validated advert. Only the reader populates it. Never persisted or shared between providers.</summary>
public sealed class AdvertAnalysis
{
    private (JobPosting Posting, Effort? Effort, JobBrief Brief)? _last;

    internal JobBrief? Find(JobPosting posting, Effort? effort) =>
        _last is { } last && last.Posting == posting && last.Effort == effort ? last.Brief : null;

    internal void Remember(JobPosting posting, Effort? effort, JobBrief brief) =>
        _last = (posting, effort, brief with
        {
            Requirements = Array.AsReadOnly(brief.Requirements.Select(requirement =>
                requirement with { Names = Array.AsReadOnly(requirement.Names.ToArray()) }).ToArray()),
        });
}
