using CvCare.Desktop.Look;
using CvCare.Domain.Applications;

namespace CvCare.Desktop.Applications;

/// <summary>The user's own record of sending a CV and what happened next.</summary>
internal sealed partial class JobProgress(
    ToastState toasts, Action<Func<JobApplication, JobApplication>> save, Action prepare, Action<SentVersion> record,
    Action viewSent, Action preview, Action forget, Func<DateOnly> today) : View
{
    private static readonly SelectOption[] Checked = [new("Checked CV"), new("Another CV"), new("Unsure")];
    private static readonly SelectOption[] Edited = [new("Checked CV"), new("Saved edits"), new("Another CV"), new("Unsure")];
    private readonly SelectState _version = new();
    private readonly ReminderEditor _reminder = new(toasts, save, today);
    private JobApplication? _job;

    public bool Changed => _reminder.Changed;

    public void Show(JobApplication job)
    {
        _job = job;
        _version.Selected = 0;
        _reminder.Show(job.Next);
    }

    public void Refresh(JobApplication job)
    {
        if (job.Id != _job?.Id)
        {
            Show(job);
            return;
        }

        if (_job.Next != job.Next || job.Closed)
        {
            _reminder.Show(job.Next);
        }

        _job = job;
    }

    protected override void Render()
    {
        if (_job is not { } job)
        {
            return;
        }

        using (Column().Gap(9))
        {
            Text("CV sent").AsHeading();
            if (job.Sent is { } sent)
            {
                if (job.AppliedOn is { } date)
                {
                    Text($"{sent.Label} · Applied {date:d MMM yyyy}").Bold().Wrap();
                }
                else
                {
                    Text(sent.Label).Bold().Wrap();
                }
                using (Row().Gap(8).WrapItems())
                {
                    if (sent.Copy is not null)
                    {
                        Button("View sent copy", ViewCopyCommand, ButtonKind.Primary);
                    }

                    Button("Remove sent record", RemoveCommand, ButtonKind.Ghost);
                }
            }
            else if (job.Status == ApplicationStatus.Draft)
            {
                Text("After you apply, change Status to Applied and confirm which CV you sent.").Small().Muted().Wrap();
            }
            else
            {
                Text("Which version did you send? This only updates your private records.").Small().Muted().Wrap();
                using (Row().Gap(8).WrapItems())
                {
                    Select(_version, job.Edition is null ? Checked : Edited, VersionCommand, label: "CV sent")
                        .MinWidth(140).Grow().MinHeight(36);
                    Button("Confirm sent CV", RecordCommand, ButtonKind.Primary);
                }

                if (Selection == SentVersion.Edited)
                {
                    Button("Preview saved edits", PreviewCommand, ButtonKind.Link).AlignSelf(Align.Start);
                }

                Text(Selection is SentVersion.Other or SentVersion.Unsure
                    ? "No copy will be stored." : "A separate copy will stay unchanged when you edit the CV.")
                    .Small().Muted().Wrap();
            }
        }

        Button("Prepare for interview", PrepareCommand).AlignSelf(Align.Start);
        if (!job.Closed)
        {
            Place(_reminder);
        }

        using (Column().Gap(9))
        {
            Text("Status history").AsHeading();
            if (job.Changes.Count == 0)
            {
                Text("New status changes will appear here.").Small().Muted().Wrap();
            }

            for (int index = job.Changes.Count - 1; index >= 0; index--)
            {
                var entry = job.Changes[index];
                using (Row(id: index).Gap(10).ItemsCenter().WrapItems())
                {
                    Badge(entry.Status.ToString(), entry.Status.Kind);
                    Text($"{entry.At.LocalDateTime:d MMM yyyy · HH:mm}").Small().Muted();
                }
            }
        }
    }

    private SentVersion Selection => (SentVersion)(_version.Selected +
        (_job?.Edition is null && _version.Selected > 0 ? 1 : 0));

    [Command]
    private void Version()
    {
    }

    [Command]
    private void Record() => record(Selection);

    [Command]
    private void Prepare() => prepare();

    [Command]
    private void Preview() => preview();

    [Command]
    private void ViewCopy() => viewSent();

    [Command]
    private void Remove() => forget();
}
