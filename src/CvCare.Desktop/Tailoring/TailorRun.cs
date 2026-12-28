using CvCare.Application.Ai;
using CvCare.Application.Tailoring;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Tailoring;

/// <summary>One CV being tailored: the job it is for, how far it has come, and what is being added before it is tailored
/// again. Any number can stand side by side, each with choices of its own.</summary>
internal sealed class TailorRun(JobPosting posting, string title, string company, Template template, ModelChoice ai)
{
    private const int NameLength = 60;
    private static int _last;

    public int Key { get; } = Interlocked.Increment(ref _last);
    public JobPosting Posting => posting;
    public string Title => title;
    public string Company => company;
    public Template Template { get; set; } = template;
    public ModelChoice Ai => ai;
    private Connection? _destination;
    private AdvertAnalysis? _analysis;

    public AdvertAnalysis AnalysisFor(Connection connection)
    {
        if (_analysis is null || _destination != connection)
        {
            _destination = connection;
            _analysis = new AdvertAnalysis();
        }

        return _analysis;
    }

    public Dictionary<string, EvidenceDraft> Drafts { get; } = [];

    /// <summary>The facts the user wants put first.</summary>
    public HashSet<FactId> Pins { get; } = [];

    /// <summary>What stops the work, while there is work.</summary>
    public CancellationTokenSource? Work { get; set; }
    public bool Queued { get; set; }

    /// <summary>The profile as it was when the user asked for the CV. What they add while it waits stays with them.</summary>
    public CareerProfile? Career { get; set; }
    public TailoringStep Step { get; set; }
    public TailoredJob? Job { get; private set; }

    /// <summary>The application it was saved as. Look it up when it's needed: it changes, and can be deleted.</summary>
    public JobApplicationId? SavedAs { get; set; }
    public bool Saving { get; set; }
    public string? Problem { get; set; }

    /// <summary>The score before the CV was last tailored again.</summary>
    public int? Before { get; private set; }

    public bool Busy => Queued || Work is not null;
    public int Additions => Drafts.Values.Count(draft => draft.Saved is not null);
    public bool Storing => Drafts.Values.Any(draft => draft.Storing);
    public bool Typing => Drafts.Values.Any(draft => draft.Unsaved);

    public string Name => Job?.Brief.Title is { Length: > 0 } known ? known : title.Length > 0 ? title : FirstLine();
    public string Place => Job?.Brief.Company ?? company;

    public TailoringOptions Options => ai.Options with
    {
        Highlights = new HashSet<FactId>([.. Pins, .. Drafts.Values.SelectMany(draft => draft.Saved?.Highlights ?? (IEnumerable<FactId>)[])]),
    };

    public static TailorRun Of(JobApplication application, Template template, ModelChoice ai) =>
        new(application.Posting, application.Brief.Title, application.Brief.Company, template, ai)
        {
            Job = new TailoredJob(application.Brief, application.Cv),
            SavedAs = application.Id,
        };

    public void Finish(TailoredJob job)
    {
        Before = Job?.Cv.Score;
        Job = job with
        {
            Brief = job.Brief with
            {
                Title = title.Length > 0 ? title : job.Brief.Title,
                Company = company.Length > 0 ? company : job.Brief.Company,
            },
        };
        SavedAs = null;

        // What was added stays first in the CVs after this one.
        Pins.UnionWith(Drafts.Values.SelectMany(draft => draft.Saved?.Highlights ?? (IEnumerable<FactId>)[]));
        Drafts.Clear();
    }

    private string FirstLine()
    {
        string line = posting.Text.Trim().Split('\n')[0].Trim();
        return line.Length > NameLength ? $"{line[..NameLength].TrimEnd()}…" : line;
    }
}
