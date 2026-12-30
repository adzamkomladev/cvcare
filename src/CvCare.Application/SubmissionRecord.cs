using CvCare.Application.Export;
using CvCare.Domain.Applications;
using CvCare.Domain.Tailoring;

namespace CvCare.Application;

public static class SubmissionRecord
{
    public static JobApplication Confirm(JobApplication job, SentVersion version, Template layout, DateTimeOffset now)
    {
        if (job.Status == ApplicationStatus.Draft || job.Sent is not null)
        {
            return job;
        }

        CvDocument? copy = version switch
        {
            SentVersion.Checked => Editions.Create(job.Cv, layout),
            SentVersion.Edited => job.Edition,
            _ => null,
        };
        Submission record = new(version, copy, now);
        return record.Valid ? job with { Sent = record } : job;
    }
}
