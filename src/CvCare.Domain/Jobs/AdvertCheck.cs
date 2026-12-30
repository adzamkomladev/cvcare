namespace CvCare.Domain.Jobs;

public enum CheckState { Baseline, Unchanged, Changed, Closed, Unverified, Redirected, Blocked, Missing, TimedOut, Different }

/// <summary>Short extracts from one comparable reading. Never keep the page itself in preferences.</summary>
public sealed record JobObservation(DateTimeOffset ReadAt, bool Pasted, string Role, string Employer,
    string Reference, string Location, DateOnly? Deadline, string DateQuote, string Closure, string[] Requirements)
{
    public bool Valid => ReadAt != default && Safe(Role, 240) && Safe(Employer, 160) && Safe(Reference, 80)
        && Safe(Location, 160) && Safe(DateQuote, 160) && Safe(Closure, 240)
        && Requirements is { Length: <= 6 } && Requirements.All(r => Safe(r, 240) && r.Length > 0)
        && (Deadline is null || JobSignals.ClosingDate(DateQuote) == Deadline);

    private static bool Safe(string value, int limit) => value is not null && value.Length <= limit && !value.Any(char.IsControl);

    public bool SameFields(JobObservation other) => Deadline == other.Deadline && Closure == other.Closure
        && Reference == other.Reference && Location == other.Location && Employer == other.Employer && Role == other.Role
        && Requirements.SequenceEqual(other.Requirements, StringComparer.Ordinal);
}

/// <summary>Successful reads and failed attempts are independent of the deadline the applicant chose.</summary>
public sealed record AdvertCheck(DateTimeOffset Attempted, CheckState State, JobObservation? Latest, JobObservation? Previous)
{
    public bool Pending { get; init; }
    public DateOnly? Rejected { get; init; }
    public bool Valid => Attempted != default && Enum.IsDefined(State) && Latest is not { Valid: false }
        && Previous is not { Valid: false } && (Latest is not null || Previous is null && State >= CheckState.Unverified)
        && (!Pending || Latest?.Deadline is not null);

    public bool NeedsReview => State >= CheckState.Closed || Pending || Latest?.Deadline is null && Previous?.Deadline is not null && !Acknowledged
        || Previous is not null && !Acknowledged;
    public bool Acknowledged { get; init; }

    public static Opportunity Failed(Opportunity job, DateTimeOffset now, CheckState state)
    {
        AdvertCheck last = job.Check ?? new AdvertCheck(now, state, null, null);
        return job with { Check = last with { Attempted = now, State = state } };
    }

    public static Opportunity Observe(Opportunity job, string text, DateTimeOffset now, bool pasted = false)
    {
        var last = job.Check;
        var before = last?.Latest;
        var read = AdvertEvidence.Read(job, text, now, pasted);
        if (read is null)
        {
            return Failed(job, now, CheckState.Unverified);
        }

        if (AdvertEvidence.Replaced(before ?? AdvertEvidence.Original(job), read) || AdvertEvidence.Replaced(AdvertEvidence.Original(job), read))
        {
            return Failed(job, now, CheckState.Different);
        }

        bool same = before?.SameFields(read) == true;
        bool first = before is null;
        CheckState state = read.Closure.Length > 0 ? CheckState.Closed
            : first ? CheckState.Baseline : same ? CheckState.Unchanged : CheckState.Changed;
        var previous = same ? last?.Previous : before;
        var accepted = job.ReviewedDate;
        var rejected = last?.Rejected;
        if (read.Deadline is { } date && (job.Deadline is null || job.Deadline == date))
        {
            accepted = new(date, DateOnly.FromDateTime(now.DateTime));
            rejected = null;
        }

        bool pending = read.Deadline is not null && read.Deadline != (accepted?.Closes ?? job.Deadline) && read.Deadline != rejected;
        return job with
        {
            ReviewedDate = accepted,
            Check = new(now, state, read, previous)
            {
                Pending = pending,
                Rejected = rejected,
                Acknowledged = same && last!.Acknowledged,
            },
        };
    }

    public static Opportunity Decide(Opportunity job, bool accept)
    {
        if (job.Check is not { Pending: true, Latest.Deadline: { } date } check)
        {
            return job;
        }

        return job with
        {
            ReviewedDate = accept ? new(date, DateOnly.FromDateTime(check.Latest.ReadAt.DateTime)) : job.ReviewedDate,
            Check = check with { Pending = false, Rejected = accept ? null : date, Acknowledged = true },
        };
    }

    public static DateOnly? WarnOn(Opportunity job) =>
        job.Check is { Pending: true, Latest.Deadline: { } date } && (job.Deadline is null || date < job.Deadline)
            ? date : job.Deadline;
}
