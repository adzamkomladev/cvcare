namespace CvCare.Domain.Jobs;

public enum DetailSource { Listing, Metadata, Pasted, Confirmed }

public sealed record JobDetail(JobField Field, string Value, string Quote, DetailSource Source)
{
    public bool Valid => Enum.IsDefined(Field) && Enum.IsDefined(Source)
        && Value is { Length: > 0 and <= 240 } && !Value.Any(char.IsControl)
        && Quote is { Length: > 0 and <= 240 } && !Quote.Any(char.IsControl);
}

public sealed record DraftReview(string ApplicationId, DateTimeOffset UpdatedAt);

public sealed record VacancyTerms(JobDetail[] Evidence, JobDetail[] Corrections)
{
    public DraftReview? ReviewedDraft { get; init; }
    public bool ReviewedRequirements { get; init; }
    public string[] Ignored { get; init; } = [];
    public bool EmployerSite { get; init; }
    public bool Valid => Evidence is { Length: <= 12 } && Corrections is { Length: <= 23 }
        && (ReviewedDraft is null || ReviewedDraft.ApplicationId is { Length: > 0 and <= 64 } && ReviewedDraft.UpdatedAt != default)
        && Evidence.All(d => d is { Valid: true, Source: not DetailSource.Confirmed })
        && Corrections.All(d => d is { Valid: true, Source: DetailSource.Confirmed })
        && Ignored is { Length: <= 6 } && Ignored.All(t => t is { Length: > 0 and <= 240 } && !t.Any(char.IsControl))
        && Corrections.DistinctBy(d => d.Field).Count() == Corrections.Length;

    public VacancyTerms Correct(JobField field, string text)
    {
        var removed = Corrections.Where(d => d.Field != field);
        return this with
        {
            Corrections = text.Length == 0 ? [.. removed] : [new(field, text, text, DetailSource.Confirmed), .. removed],
        };
    }

    public static VacancyTerms Read(string text, bool pasted = false, string[]? metadata = null)
    {
        List<JobDetail> found = [];
        void Include(string line, DetailSource source)
        {
            if (line.Length is 0 or > 240 || line.Any(char.IsControl))
            {
                return;
            }
            foreach (var detail in ConditionReader.Read(line, source))
            {
                if (found.Count < 12 && !found.Contains(detail))
                {
                    found.Add(detail);
                }
            }
        }

        foreach (var item in metadata ?? [])
        {
            Include(item, DetailSource.Metadata);
        }
        foreach (string sentence in ConditionReader.Lines(text))
        {
            Include(sentence.Trim(), pasted ? DetailSource.Pasted : DetailSource.Listing);
            if (found.Count == 12)
            {
                break;
            }
        }
        return new([.. found], []);
    }
}
