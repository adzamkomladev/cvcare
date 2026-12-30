using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Tailoring;

/// <summary>The CVs being tailored: a few at once, the others in turn.</summary>
public sealed partial class TailorPage
{
    // Each asks its provider several things at a time. More at once would trip the rate limits of a new key.
    private const int AtOnce = 3;

    private readonly List<TailorRun> _runs = [];

    /// <summary>How many CVs are being made or wait for their turn.</summary>
    public int Running => _runs.Count(run => run.Busy);

    /// <summary>Opens a saved CV to be tailored again. The saved one stays as it is.</summary>
    public void Resume(JobApplication application, string? requirement)
    {
        TailorRun? run = _runs.Find(run => run.SavedAs == application.Id);
        if (run is null)
        {
            Template layout = application.Layout ?? TemplateCatalog.Default(workspace.Preferences);
            ModelChoice ai = _ai.Copy();
            ai.Use(workspace.Preferences.Connection);
            run = TailorRun.Of(application, layout, ai);
            _runs.Insert(0, run);
        }

        if (requirement is not null)
        {
            run.Drafts.TryAdd(requirement, new EvidenceDraft(workspace.Profile));
        }

        Open(run);
    }

    [Command]
    private void Open(TailorRun run)
    {
        _open = run;
        if (run is { Job: { } job, Busy: false })
        {
            _review.Show(job.Cv, run, this);
        }
    }

    [Command]
    private void Tailor()
    {
        if (!Ready || !workspace.Profile.HasEvidence || _adding || Fetching)
        {
            return;
        }

        JobPosting posting = new(_advert.Value) { Source = VacancyLink.From(_url.Value, _source) };
        TailorRun run = new(posting, _title.Value.Trim(), _company.Value.Trim(), FormTemplate, _ai.Copy());
        _runs.Insert(0, run);
        _open = run;
        Clear();
        Make(run);
    }

    [Command]
    private void Make(TailorRun run)
    {
        if (!run.Busy && !run.Saving && !run.Storing && run.Ai.Connection.Valid)
        {
            run.Queued = true;
            run.Career = run.Ai.SelectedProfile(workspace.Profile);
            run.Problem = null;
            run.Step = TailoringStep.ReadingAdvert;
            Next();
        }
    }

    private void Next()
    {
        int free = AtOnce - _runs.Count(run => run.Work is not null);
        foreach (TailorRun run in _runs.Where(run => run.Queued).Reverse().Take(free).ToArray())
        {
            run.Queued = false;
            Work(run);
        }
    }

    private async void Work(TailorRun run)
    {
        using CancellationTokenSource work = new();
        run.Work = work;
        try
        {
            CareerProfile career = run.Career ?? workspace.Profile;
            Connection connection = run.Ai.Connection;

            // The steps come from whichever thread the work is on; Post brings them to this one.
            TailoringResult result = connection.Provider == Provider.Offline
                ? await Task.Run(() => OfflineTailor.Tailor(career, run.Posting, work.Token), work.Token)
                : await new CvTailor(services.Providers.Connect(connection), run.Options, run.AnalysisFor(connection)).TailorAsync(
                    career, run.Posting, step => Post(StepCommand(run, step)), work.Token);
            work.Token.ThrowIfCancellationRequested();
            Finish(run, result);
        }
        catch (StorageException problem)
        {
            run.Problem = problem.Message;
        }
        catch (OperationCanceledException)
        {
            // The user pressed Stop: whatever there was before stays.
        }
        finally
        {
            run.Work = null;
            Next();
        }

        if (_open == run)
        {
            Open(run);
        }
    }

    private void Finish(TailorRun run, TailoringResult result)
    {
        bool seen = Showing && _open == run;
        switch (result)
        {
            case TailoredJob job:
                _added.ExceptWith(run.Options.Highlights);
                run.Finish(job);
                if (!seen)
                {
                    toasts.Show($"{run.Name} is ready", NoticeKind.Success);
                }

                break;
            case AiFailure failure:
                run.Problem = failure.Message;
                if (!seen)
                {
                    toasts.Show($"{run.Name} couldn't be tailored", NoticeKind.Error);
                }

                break;
        }
    }

    [Command]
    private void Step(TailorRun run, TailoringStep step) => run.Step = step;

    [Command]
    private void Stop(TailorRun run)
    {
        run.Work?.Cancel();
        if (run.Queued)
        {
            // Nothing had begun that would show the CV again as it ends.
            run.Queued = false;
            if (_open == run)
            {
                Open(run);
            }
        }
    }
}
