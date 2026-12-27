using CvCare.Application.Ports;

namespace CvCare.Desktop.Updates;

/// <summary>One update at a time, shared by the window and Settings. Only a user action opens a file.</summary>
internal sealed class UpdateCenter(IAppUpdates? source) : IDisposable
{
    private CancellationTokenSource? _work;
    private Version? _dismissed;
    private string _status = "Check GitHub for a newer version.";

    public bool Enabled => source is not null;
    public double NextCheck { get; private set; }
    public bool Busy => _work is not null;
    public AppUpdate? Available { get; private set; }
    public DownloadedUpdate? Ready { get; private set; }
    public string? Error { get; private set; }
    public bool Reviewing { get; set; }
    public int Percent { get; private set; }
    public bool Visible => Available is { } update && update.Version != _dismissed;
    public string Status => Busy && !Reviewing ? "Checking for updates…" : _status;

    public async Task CheckAsync(double now, bool manual)
    {
        NextCheck = now + 3600;
        if (source is null || Busy || Reviewing)
        {
            return;
        }

        using CancellationTokenSource work = _work = new();
        try
        {
            UpdateCheck result = await source.CheckAsync(work.Token);
            work.Token.ThrowIfCancellationRequested();
            switch (result)
            {
                case AppUpdate update:
                    if (Available?.Version != update.Version)
                    {
                        Ready = null;
                        Error = null;
                    }

                    Available = update;
                    _status = $"CV Care v{update.Version} is available.";
                    if (manual)
                    {
                        _dismissed = null;
                        Reviewing = true;
                    }
                    break;
                case UpToDate:
                    _status = "CV Care is up to date.";
                    Available = null;
                    Ready = null;
                    Error = null;
                    break;
                case UpdateProblem problem:
                    _status = problem.Message;
                    break;
            }
        }
        catch (OperationCanceledException) when (work.IsCancellationRequested) { }
        finally
        {
            _work = null;
        }
    }

    public async Task ProceedAsync()
    {
        if (Busy || !Reviewing || Available is not { } update)
        {
            return;
        }

        using CancellationTokenSource work = _work = new();
        Error = null;
        Percent = 0;
        try
        {
            if (Ready is { } package)
            {
                UpdateProblem? problem = await package.OpenAsync(work.Token);
                Error = problem?.Message;
                if (problem is null)
                {
                    Dismiss();
                }
                else if (!problem.CanOpenManually)
                {
                    Ready = null;
                }
                return;
            }

            Progress<int> progress = new(value =>
            {
                if (_work == work)
                {
                    Percent = value;
                }
            });
            UpdateDownload result = await update.DownloadAsync(progress, work.Token);
            work.Token.ThrowIfCancellationRequested();
            switch (result)
            {
                case DownloadedUpdate downloaded:
                    Ready = downloaded;
                    break;
                case UpdateProblem problem:
                    Error = problem.Message;
                    break;
            }
        }
        catch (OperationCanceledException) when (work.IsCancellationRequested) { }
        finally
        {
            _work = null;
        }
    }

    public void Dismiss()
    {
        Reviewing = false;
        _dismissed = Available?.Version;
    }

    public void Cancel() => _work?.Cancel();

    // The operation owns the token source and disposes it when cancellation completes.
    public void Dispose() => Cancel();
}
