using CvCare.Application.Ai;
using CvCare.Domain.Common;

namespace CvCare.Application.Discovery;

public enum CvSource { Profile, General, Tailored, Edition, Imported }

/// <summary>Freeze precisely the fields a user reviewed. Never expand a recurring request from new personal data.</summary>
public sealed record SearchSpec(string Query, string Focus, CvSource Source, JobApplicationId? ApplicationId,
    Provider Provider, string Model, string Gateway)
{
    public string Input => $"Search: {Query}\nCareer focus: {Focus}";
    public Connection Connection => new(Provider, Model);
    public bool Valid => !string.IsNullOrWhiteSpace(Query) && Input.Length <= 4000 && Enum.IsDefined(Source)
        && (Source is CvSource.Tailored or CvSource.Edition) == ApplicationId.HasValue
        && (ApplicationId is null || ApplicationId.Value.Value is { Length: > 0 and <= 64 })
        && Provider is Provider.ChatGPT or Provider.OpenAI or Provider.Claude && Connection.Valid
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
