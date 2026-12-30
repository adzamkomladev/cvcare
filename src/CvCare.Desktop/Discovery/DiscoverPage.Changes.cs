using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private string? _detail;
    private string? _manage;
    private bool _pasting;
    private readonly TextEditor _paste = new() { Multiline = true };

    private void CloseDetails()
    {
        ResetBrief();
        _report = _detail = _manage = null;
        _paste.Value = "";
        _pasting = false;
        CloseActions();
    }

    [Command]
    private void CheckDetails(Opportunity job)
    {
        bool open = _detail == job.Identity;
        CloseDetails();
        Hide();
        _comparing = null;
        _detail = open ? null : job.Identity;
    }

    private void SavedStatus(Opportunity job)
    {
        var sources = Kept.Sources(job);
        var candidate = sources.Select(Kept.Suggest).FirstOrDefault(j => j is not null);
        bool expanded = _detail == job.Identity;
        bool managing = _manage == job.Identity;
        if (job.Check is { } || sources.Length > 1 || candidate is not null || expanded || managing || job.Archived)
        {
            using (Row().Gap(10).ItemsCenter().WrapItems())
            {
                if (job.Archived)
                {
                    Button("Restore", ArchiveCommand(job), ButtonKind.Link).Disabled(Busy);
                }
                if (job.Check is { } check)
                {
                    Text($"{Status(check)} · {check.Attempted:d MMM, HH:mm}").Small().Bold(check.NeedsReview).Wrap();
                }
                if (expanded || job.Check is not null)
                {
                    Button(expanded ? "Hide details" : "View details", CheckDetailsCommand(job), ButtonKind.Link).Disabled(Busy);
                }
                if (sources.Length > 1 || candidate is not null || managing)
                {
                    bool flagged = sources.Skip(1).Any(j => j.Check?.NeedsReview == true);
                    string name = managing ? "Hide sources" : candidate is not null ? "Possible match"
                        : flagged ? "Review sources" : $"{sources.Length} sources";
                    Button(name, ManageCommand(job), ButtonKind.Link).Disabled(Busy);
                }
            }
        }

        if (expanded)
        {
            Rule();
            Reading(job);
        }
        if (managing)
        {
            Rule();
            SourceList(job, sources, candidate);
        }
    }

    private static string Status(AdvertCheck check) => check.State switch
    {
        CheckState.Blocked => "Access blocked",
        CheckState.TimedOut => "Site timed out",
        CheckState.Redirected => "Redirect stopped",
        CheckState.Missing => "Page missing",
        CheckState.Different => "Possibly a different job",
        CheckState.Unverified => "Couldn’t verify advert",
        CheckState.Closed => "Closure reported",
        _ when check.Pending => "Deadline changed",
        _ when check.Previous is not null && !check.Acknowledged => "Advert changed",
        CheckState.Baseline => "First reading",
        _ => "Checked",
    };
}
