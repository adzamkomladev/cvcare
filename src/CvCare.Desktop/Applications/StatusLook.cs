using CvCare.Domain.Applications;

namespace CvCare.Desktop.Applications;

internal static class StatusLook
{
    extension(ApplicationStatus status)
    {
        /// <summary>The colour a status is shown in.</summary>
        public NoticeKind Kind => status switch
        {
            ApplicationStatus.Offer => NoticeKind.Success,
            ApplicationStatus.Applied => NoticeKind.Info,
            ApplicationStatus.Interviewing => NoticeKind.Warning,
            ApplicationStatus.Rejected => NoticeKind.Error,
            _ => NoticeKind.Neutral,
        };
    }
}
