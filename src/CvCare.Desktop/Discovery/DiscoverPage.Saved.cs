using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private Shortlist _saved = new([]);
    private Opportunity[] _changes = [];
    private Opportunity[] _duplicates = [];
    private readonly SelectState _filter = new();
    private SelectOption[] _filters = [];
    private readonly List<Opportunity> _selection = [];
    private bool _selecting;
    private int _finished;
    private string? _report;

    private Shortlist Kept
    {
        get
        {
            if (!ReferenceEquals(_saved.All, workspace.Preferences.SavedJobs))
            {
                _saved = new(workspace.Preferences.SavedJobs);
                _changes = [.. _saved.Active.Where(j => _saved.Sources(j).Any(s => s.Check?.NeedsReview == true))];
                _duplicates = [.. _saved.Active.Where(j => _saved.Sources(j).Any(s => _saved.Suggest(s) is not null))];
                _filters = [new("All saved"), new($"Needs review · {_changes.Length}"),
                    new($"Possible matches · {_duplicates.Length}"), new($"Archived · {_saved.Archived.Length}")];
            }

            return _saved;
        }
    }

    private Opportunity[] Filtered => _filter.Selected switch
    {
        1 => _changes,
        2 => _duplicates,
        3 => Kept.Archived,
        _ => Kept.Active,
    };

    private void SavedHeader()
    {
        if (!_comparisonMode && _assessing is null && Kept.All.Count > 0 && _spotlight is null && !_selecting)
        {
            Select(_filter, _filters, FilterJobsCommand, label: "Filter saved jobs").Width(186).MinHeight(36).Disabled(Busy);
            if (_filter.Selected != 3)
            {
                if (Kept.Active.Length >= 2)
                {
                    Button("Compare jobs", ChooseComparisonCommand).Disabled(Busy);
                }
                Button("Check jobs", ChooseJobsCommand).Disabled(Busy || Filtered.Length == 0);
            }
        }
    }

    [Command]
    private void FilterJobs()
    {
        CloseShortlist();
        _comparisonMode = false;
        _assessing = null;
        _visible = 10;
        _report = null;
        _selecting = false;
        _selection.Clear();
        _comparing = null;
        CloseDetails();
        Hide();
    }

    [Command]
    private void ChooseJobs()
    {
        FilterJobs();
        _selecting = true;
    }

    private void ChooseSources()
    {
        using (Sheet("select-checks", 14))
        {
            Heading("Check saved jobs", "Select up to five links. CV Care reads each page once from this device. No CV or AI request is sent.");
            using (Row().Gap(10).ItemsCenter().WrapItems())
            {
                if (_work is null)
                {
                    Button($"Check selected ({_selection.Count})", RunChecksCommand, ButtonKind.Primary,
                        label: "Check selected").Disabled(Busy || _selection.Count == 0);
                    Button("Cancel", FilterJobsCommand, ButtonKind.Ghost);
                }
                else
                {
                    Spinner(label: "Checking adverts");
                    Text($"{_finished} of {_selection.Count} checked");
                    Button("Stop checking", StopCommand);
                }
            }

            var sources = Filtered.SelectMany(Kept.Sources).Take(_visible + 1).ToArray();
            foreach (var job in sources.Take(_visible))
            {
                using (Column(id: job.Url).Gap(3))
                {
                    bool chosen = _selection.Contains(job);
                    Checkbox(job.Title, chosen, MarkSourceCommand(job)).Disabled(Busy || !chosen && _selection.Count == AdvertBatch.Limit);
                    Text(job.Url).Small().Muted().Wrap();
                }
            }
            if (sources.Length > _visible)
            {
                Button("Show more links", ShowMoreCommand).AlignSelf(Align.Start);
            }
        }
    }

    [Command]
    private void MarkSource(Opportunity job)
    {
        if (!_selection.Remove(job) && _selection.Count < AdvertBatch.Limit)
        {
            _selection.Add(job);
        }
    }

    [Command]
    private async void RunChecks()
    {
        using CancellationTokenSource work = new();
        _work = work;
        _problem = null;
        _finished = 0;
        string action = "Checked";
        try
        {
            await new AdvertBatch(workspace, services.Adverts).RunAsync([.. _selection], n => _finished = n, work.Token);
        }
        catch (OperationCanceledException) when (work.IsCancellationRequested)
        {
            action = "Stopped after";
        }
        catch (StorageException error)
        {
            _problem = error.Message;
            action = "Saved";
        }
        finally
        {
            _work = null;
            foreach (var job in _selection.Take(_finished))
            {
                _read.Remove(job.Identity);
            }

            int count = _selection.Count;
            _filter.Selected = 0;
            FilterJobs();
            string noun = count == 1 ? "link" : "links";
            _report = $"{action} {_finished} of {count} {noun}";
        }
    }
}
