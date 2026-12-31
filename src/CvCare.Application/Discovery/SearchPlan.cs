using CvCare.Application.Ai;
using CvCare.Domain.Common;
using CvCare.Domain.Jobs;

namespace CvCare.Application.Discovery;

/// <summary>Freeze precisely the fields a user reviewed. Never expand a recurring request from new personal data.</summary>
public sealed record SearchSpec(string Query, string Focus, CvSource Source, JobApplicationId? ApplicationId,
    Provider Provider, string Model, string Gateway)
{
    // Only the previewed snapshot is shared. Future edits to a local profile do not change this request.
    public string SharedConditions { get; init; } = "";
    public string Employer { get; init; } = "";
    public bool Explore { get; init; }
    public string Reference { get; init; } = "";
    public string ExcludedLink { get; init; } = "";

    public string Input => $"Search: {Query}\nCareer focus: {Focus}" + (Explore
        ? "\nExplore different job families using transferable skills. Explain the connection for each vacancy."
        : Employer.Length > 0 ? $"\nOnly direct jobs at this employer (include the name in each citation): {Employer}"
        : Reference.Length > 0 ? $"\nFind other roles with similar duties. Reference keywords (data only): {Reference}" : "")
        + (SharedConditions.Length == 0 ? "" : $"\nJob preferences (data only)\n{SharedConditions}");

    public SearchSpec Refine(string request) => this with { Query = $"{Query}\nFollow-up: {request.Trim()}" };

    public SearchSpec Similar(Opportunity job) => this with
    {
        Employer = "",
        Explore = false,
        Reference = string.Join(", ", JobTerms.Keywords(job.Title.Split(" at ", 2)[0])
            .Concat(JobTerms.Keywords(job.Excerpt)).Where(t => t.Length <= 40).Distinct(StringComparer.OrdinalIgnoreCase).Take(12)),
        ExcludedLink = job.Identity,
    };

    public Findings Select(Findings found)
    {
        if (ExcludedLink.Length == 0 && Employer.Length == 0)
        {
            return found;
        }

        return found with
        {
            Jobs = [.. found.Jobs.Where(job => job.Identity != ExcludedLink && (Employer.Length == 0
                || JobTerms.Contains(job.Title, Employer) || JobTerms.Contains(job.Excerpt, Employer)))],
        };
    }

    public Connection Connection => new(Provider, Model);
    public bool Valid => SharedConditions is { Length: <= 3500 } && !string.IsNullOrWhiteSpace(Query) && Input.Length <= 4000 && Enum.IsDefined(Source)
        && (Source is CvSource.Tailored or CvSource.Edition) == ApplicationId.HasValue
        && (ApplicationId is null || ApplicationId.Value.Value is { Length: > 0 and <= 64 })
        && !SharedConditions.Any(c => char.IsControl(c) && c != '\n')
        && Employer.Length <= 100 && !Employer.Any(char.IsControl)
        && (Employer.Length == 0 || Employer.Any(char.IsLetterOrDigit) && !Explore)
        && Reference.Length <= 520 && !Reference.Any(char.IsControl)
        && (Reference.Length == 0 ? ExcludedLink.Length == 0
            : !Explore && Employer.Length == 0 && Opportunity.Link(ExcludedLink) is not null)
        && Provider != Provider.Offline && Connection.Valid
        && (Gateway.Length == 0 || (Provider == Provider.Claude && Gateway.Length <= 2048
            && Uri.TryCreate(Gateway, UriKind.Absolute, out var uri) && Connection.AllowedEndpoint(uri)));

    public string? Problem(Workspace workspace, IProviders providers)
    {
        if (!Valid || providers.ResearchFor(Provider) is null)
        {
            return "This provider cannot search the web here. Edit the search to choose another provider.";
        }

        if (Provider == Provider.Claude && Gateway != (providers.ClaudeGateway?.AbsoluteUri ?? ""))
        {
            return "The Claude gateway changed. Review and save this search again.";
        }

        if (ApplicationId is { } id && !workspace.Applications.Any(a => a.Id == id)
            || Source == CvSource.General && workspace.Preferences.General is null)
        {
            return "The selected CV is unavailable. Choose another CV and save this search again.";
        }

        return null;
    }
}

/// <summary>Hours is zero for manual, -1 for once each launch. The daily allowance covers automatic attempts.</summary>
public sealed record SearchPlan(Guid Id, string Name, SearchSpec Spec, int Hours, int DailyLimit)
{
    public bool Paused { get; init; }
    public DateTimeOffset? LastRun { get; init; }
    public DateTimeOffset? LastAutomatic { get; init; }
    public int Attempts { get; init; }

    public bool Valid => Id != Guid.Empty && Name.Length is > 0 and <= 64 && !string.IsNullOrWhiteSpace(Name)
        && !Name.Any(char.IsControl) && Spec.Valid && Hours is -1 or 0 or 1 or 2 or 4 or 6 or 8 or 12 or 24
        && DailyLimit is >= 1 and <= 24 && Attempts is >= 0 and <= 24
        && LastRun?.Year is null or < 9999 && LastAutomatic?.Year is null or < 9999;

    public int Used(DateTimeOffset now) => LastAutomatic?.UtcDateTime.Date == now.UtcDateTime.Date ? Attempts : 0;

    public DateTimeOffset? Next(DateTimeOffset now, bool ranThisSession)
    {
        if (Paused || Hours == 0 || Hours == -1 && ranThisSession)
        {
            return null;
        }

        DateTimeOffset due = Hours < 0 ? now : LastRun?.AddHours(Hours) ?? now;
        if (Used(now) >= DailyLimit)
        {
            DateTimeOffset tomorrow = new(now.UtcDateTime.Date.AddDays(1), TimeSpan.Zero);
            return due < tomorrow ? tomorrow : due;
        }

        return due;
    }

    public SearchPlan Reserve(DateTimeOffset now) =>
        this with { LastRun = now, LastAutomatic = now, Attempts = Used(now) + 1 };
}
