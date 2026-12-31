using CvCare.Application.Discovery;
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
        _report = null;
        _checking = job;
        _comparing = null;
        CloseDetails();
        _review = null;
        _problem = null;
        try
        {
            var result = await services.Adverts.FetchAsync(job.Url, work.Token);
            work.Token.ThrowIfCancellationRequested();
            _text = result is SourceText { Text.Length: > 0 and <= 60_000 } source ? source.Text : "";
            _review = job;
            RecordReview(job, result);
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
        if (_review?.Identity == job.Identity && import(new(job.Url, job.Origin), _text))
        {
            open(Section.Tailor);
        }
        else
        {
            _problem = "Finish or clear the existing job in Tailor a CV before opening another advert.";
        }
    }

    private readonly Dictionary<string, Opportunity> _observations = [];

    private void RecordReview(Opportunity job, ReadResult result)
    {
        var saved = Kept.Find(job);
        var source = saved ?? _observations.GetValueOrDefault(job.Identity) ?? job;
        var updated = AdvertBatch.Record(source, result, workspace.LocalNow);
        if (_observations.Count >= 100)
        {
            _observations.Remove(_observations.Keys.First());
        }

        _observations[job.Identity] = updated;
        if (_text.Length > 0 && updated.Check?.State < CheckState.Unverified)
        {
            if (_read.Count >= 100)
            {
                _read.Remove(_read.Keys.First());
            }
            _read[job.Identity] = JobSignals.Read(job, _text);
        }

        if (saved is not null)
        {
            Replace(saved, updated);
        }
        _listed = null;
    }

    private void Replace(Opportunity job, Opportunity updated)
    {
        Change(p => p with { SavedJobs = [.. p.SavedJobs.Select(j => ReferenceEquals(j, job) ? updated : j)] });
    }

    [Command]
    private void Save(Opportunity job)
    {
        if (Kept.Find(job) is not null)
        {
            _observations.Remove(job.Identity);
            _read.Remove(job.Identity);
            Change(p => p with { SavedJobs = new Shortlist(p.SavedJobs).Unlink(job, remove: true) });
            return;
        }

        var cached = _observations.GetValueOrDefault(job.Identity);
        var saved = job with { Conditions = cached?.Conditions, ReviewedDate = cached?.ReviewedDate ?? job.ReviewedDate, Check = cached?.Check };
        Change(p => p with { SavedJobs = [saved, .. p.SavedJobs] });
    }

    [Command]
    private void Dismiss(Opportunity job)
    {
        CloseActions();
        _less = null;
        _suggestions = [.. JobTerms.Keywords(job.Title).Concat(JobTerms.Keywords(job.Excerpt)
                .Where(t => t is "Hybrid" or "Remote" or "Onsite" or "Contract"))
            .Where(term => term.Length is > 1 and <= 32 && !Data.Deprioritised.Contains(term, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(5)];
        Change(p => p with
        {
            DismissedJobs = [job.Identity, .. p.DismissedJobs.Take(499)],
        }, job.Identity);
    }

    private string[] _suggestions = [];
    private string? _less;

    private void Feedback()
    {
        using (Column().Gap(6))
        {
            using (Row().Gap(8).WrapItems().ItemsCenter())
            {
                Text("Job dismissed").Small().Bold();
                Button("Undo", UndoCommand).Disabled(Busy);
            }

            if (_less is not null)
            {
                Text($"Recommended will show jobs mentioning {_less} lower down.").Small().Muted().Wrap();
            }
            else if (_suggestions.Length > 0)
            {
                Text("Optional · move similar jobs lower in Recommended. Choose a term to remember on this device.").Small().Muted().Wrap();
                using (Row().Gap(6).WrapItems())
                {
                    foreach (string term in _suggestions)
                    {
                        Button(term, LessCommand(term), id: term, label: $"Show fewer {term} jobs").Disabled(Busy);
                    }
                }
            }
        }
    }

    [Command]
    private void Less(string term)
    {
        _less = term;
        Change(p => p with { Discovery = p.Discovery.PreferLess(term) }, _dismissed);
    }

    [Command]
    private void Undo() => Change(p => p with
    {
        DismissedJobs = [.. p.DismissedJobs.Where(id => id != _dismissed)],
        Discovery = _less is null ? p.Discovery : p.Discovery.ForgetPreference(_less),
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
