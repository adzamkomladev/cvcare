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
    public AdvertDeadline? Proposal { get; init; }
    public string ProposalQuote { get; init; } = "";
    public bool Pending => Proposal is not null;
    public DateOnly? Rejected { get; init; }
    public bool Valid => Attempted != default && Enum.IsDefined(State) && Latest is not { Valid: false }
        && Previous is not { Valid: false } && (Latest is not null || Previous is null && State >= CheckState.Unverified)
        && ProposalQuote is { Length: <= 160 } && (Proposal is null || Latest is not null
            && Proposal.Closes is { } date && Proposal.ReadOn != default && JobSignals.ClosingDate(ProposalQuote) == date);

    public bool NeedsReview => State >= CheckState.Closed || Pending || Previous is not null && !Acknowledged;
    public bool Acknowledged { get; init; }

    public static Opportunity Failed(Opportunity job, DateTimeOffset now, CheckState state)
    {
        AdvertCheck last = job.Check ?? new AdvertCheck(now, state, null, null);
        return job with { Check = last with { Attempted = now, State = state } };
    }

    public static Opportunity Observe(Opportunity job, string text, DateTimeOffset now, bool pasted = false, string[]? metadata = null)
    {
        var last = job.Check;
        var before = last?.Latest;
        var read = AdvertEvidence.Read(job, text, now, pasted);
        if (read is null)
        {
            return Failed(job, now, CheckState.Unverified);
        }

        if (before is not null && AdvertEvidence.Replaced(before, read) || AdvertEvidence.Replaced(AdvertEvidence.Original(job), read))
        {
            return Failed(job, now, CheckState.Different);
        }

        var terms = VacancyTerms.Read(text, pasted, metadata) with
        {
            Corrections = job.Conditions?.Corrections ?? [],
            EmployerSite = job.Conditions?.EmployerSite == true,
        };
        static (JobField, string, string) Content(JobDetail item) => (item.Field, item.Value, item.Quote);
        bool same = before?.SameFields(read) == true
            && (job.Conditions?.Evidence ?? []).Select(Content).SequenceEqual(terms.Evidence.Select(Content));
        if (same && job.Conditions is { } previousTerms)
        {
            terms = previousTerms with { Evidence = terms.Evidence };
        }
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

        var proposal = read.Deadline is null ? last?.Proposal
            : read.Deadline != (accepted?.Closes ?? job.Deadline) && read.Deadline != rejected
                ? new AdvertDeadline(read.Deadline, DateOnly.FromDateTime(now.DateTime)) : null;
        return job with
        {
            Conditions = terms,
            ReviewedDate = accepted,
            Check = new(now, state, read, previous)
            {
                Proposal = proposal,
                ProposalQuote = proposal is null ? "" : read.Deadline is null ? last!.ProposalQuote : read.DateQuote,
                Rejected = rejected,
                Acknowledged = same && last!.Acknowledged,
            },
        };
    }

    public static Opportunity Decide(Opportunity job, bool accept)
    {
        if (job.Check is not { Proposal.Closes: { } date } check)
        {
            return job;
        }

        return job with
        {
            ReviewedDate = accept ? check.Proposal : job.ReviewedDate,
            Check = check with { Proposal = null, ProposalQuote = "", Rejected = accept ? null : date, Acknowledged = true },
        };
    }

    public static DateOnly? WarnOn(Opportunity job, DateOnly? today = null) =>
        job.Check is { Proposal.Closes: { } date } && (today is null || date >= today)
            && (job.Deadline is null || job.Deadline < today || date < job.Deadline)
            ? date : job.Deadline;
}
