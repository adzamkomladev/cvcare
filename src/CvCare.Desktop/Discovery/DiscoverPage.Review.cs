using CvCare.Application.Ports;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    [Command]
    private void Hide() => (_review, _text) = (null, "");

    private string Verification(Opportunity job)
    {
        if (_text.Length == 0)
        {
            return "Page unavailable";
        }

        if (job.IsSummary)
        {
            return "Source retrieved · compare with AI summary";
        }

        string page = string.Join(' ', _text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return page.Contains(job.Excerpt, StringComparison.OrdinalIgnoreCase)
            ? "Excerpt confirmed · check availability" : "Page retrieved · excerpt unconfirmed";
    }

    [Command]
    private async void Review(Opportunity job)
    {
        using CancellationTokenSource work = new();
        _work = work;
        _checking = job;
        _review = null;
        _problem = null;
        try
        {
            var result = await services.Adverts.FetchAsync(job.Url, work.Token);
            work.Token.ThrowIfCancellationRequested();
            _text = result is SourceText { Text.Length: > 0 and <= 60_000 } source ? source.Text : "";
            _review = job;
        }
        catch (OperationCanceledException) when (work.IsCancellationRequested)
        {
            // Leave the search results intact.
        }
        finally
        {
            _work = null;
            _checking = null;
        }
    }

    [Command]
    private void Tailor(Opportunity job)
    {
        if (_review == job && import(job.Url, _text))
        {
            open(Section.Tailor);
        }
        else
        {
            _problem = "Finish or clear the existing job in Tailor a CV before opening another advert.";
        }
    }

    [Command]
    private void Save(Opportunity job) => Change(p => p with
    {
        SavedJobs = p.SavedJobs.Any(j => j.Identity == job.Identity)
            ? [.. p.SavedJobs.Where(j => j.Identity != job.Identity)] : [job, .. p.SavedJobs],
    });

    [Command]
    private void Dismiss(Opportunity job) => Change(p => p with
    {
        DismissedJobs = [job.Identity, .. p.DismissedJobs.Take(499)],
    }, job.Identity);

    [Command]
    private void Undo() => Change(p => p with
    {
        DismissedJobs = [.. p.DismissedJobs.Where(id => id != _dismissed)],
    });

    private async void Change(Func<Preferences, Preferences> change, string? dismissed = null)
    {
        _writing = true;
        _problem = null;
        try
        {
            await workspace.UpdateAsync(change, CancellationToken.None);
            _dismissed = dismissed;
        }
        catch (StorageException error)
        {
            _problem = error.Message;
        }
        finally
        {
            _writing = false;
        }
    }
}
