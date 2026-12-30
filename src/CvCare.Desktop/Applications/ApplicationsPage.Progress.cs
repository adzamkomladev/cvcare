using CvCare.Application;
using CvCare.Desktop.Components;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;

namespace CvCare.Desktop.Applications;

public sealed partial class ApplicationsPage
{
    private readonly PrintPreview _copy = new(paper);
    private bool _removingRecord;
    private bool _showSent;
    private JobApplicationId? _pendingVisit;
    private DateOnly Today => DateOnly.FromDateTime(workspace.LocalNow.DateTime);
    private JobProgress Tracking => field ??= new(toasts, Save, Record, ViewSent, () => _removingRecord = true, () => Today);

    private void Record(SentVersion version)
    {
        var layout = _review.Layout;
        Save(job => SubmissionRecord.Confirm(job, version, layout, workspace.LocalNow));
    }

    private void ViewSent()
    {
        if (Find(_openId)?.Sent?.Copy is { } copy)
        {
            _showSent = true;
            _copy.Show(copy);
        }
    }

    private void SentCopy(JobApplication job)
    {
        using (Header("Sent copy", $"{job.Brief.Title} · {job.Sent!.Label} · {_copy.Summary}", BackFromCopyCommand))
        {
            Text("Read only").Muted().Small();
        }

        using (Body("sent-copy"))
        {
            Place(_copy);
        }
    }

    [Command]
    private void BackFromCopy() => _showSent = false;

    [Command]
    private void KeepRecord() => _removingRecord = false;

    [Command]
    private void RemoveRecord()
    {
        _removingRecord = false;
        Save(job => job with { Sent = null });
    }
}
