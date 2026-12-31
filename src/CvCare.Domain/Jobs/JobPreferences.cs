using CvCare.Domain.Common;

namespace CvCare.Domain.Jobs;

public enum JobField
{
    Workplace, Eligibility, Location, Employment, Salary, BasePay, TotalPay, Disclosed, Sponsorship, Relocation,
    Travel, OfficeDays, Schedule, Hours, TimeZone, Role, Seniority, Leadership, Industry, Skill, Experience, Interview, Other,
}

public enum ImportanceLevel { Required, Preferred, Avoid }

public sealed record PreferenceRule(JobField Field, ImportanceLevel Level, string Value)
{
    public static string Label(JobField field) => field switch
    {
        JobField.Eligibility => "Eligible from",
        JobField.Salary => "Minimum pay",
        JobField.BasePay => "Base pay",
        JobField.TotalPay => "Total compensation",
        JobField.Disclosed => "Pay disclosed",
        JobField.OfficeDays => "Office attendance",
        JobField.TimeZone => "Time zone",
        JobField.Hours => "Working hours",
        JobField.Employment => "Employment type",
        JobField.Skill => "Technology",
        _ => field.ToString(),
    };

    public static bool Monetary(JobField field) => field is JobField.Salary or JobField.BasePay or JobField.TotalPay;
    public bool Valid => Enum.IsDefined(Field) && Enum.IsDefined(Level) && Value is { Length: > 0 and <= 100 }
        && Value.Any(char.IsLetterOrDigit) && !Value.Any(char.IsControl)
        && (!Monetary(Field) || SalaryRange.Parse(Value)?.IsFloor == true)
        && (Field != JobField.Workplace || Value is "Remote" or "Hybrid" or "On-site")
        && (Field is not (JobField.Sponsorship or JobField.Relocation or JobField.Disclosed) || Value is "Yes" or "No");
    public string Description => $"{Level} · {Label(Field)} · {Value}";
}

public sealed record JobPreferences(Guid Id, string Name, PreferenceRule[] Rules)
{
    public Exchange? Conversion { get; init; }
    public CvSource? Basis { get; init; }
    public JobApplicationId? CvId { get; init; }

    public bool Valid => Id != Guid.Empty && Name is { Length: > 0 and <= 48 } && !string.IsNullOrWhiteSpace(Name)
        && !Name.Any(char.IsControl) && Rules is { Length: > 0 and <= 32 } && Rules.All(r => r is { Valid: true })
        && Rules.DistinctBy(r => (r.Field, r.Value.ToUpperInvariant())).Count() == Rules.Length
        && Conversion is not { Valid: false } && (Basis is null || Enum.IsDefined(Basis.Value) && Basis != CvSource.Imported)
        && (Basis is CvSource.Tailored or CvSource.Edition) == CvId.HasValue
        && (CvId is null || CvId.Value.Value is { Length: > 0 and <= 64 });

    public static bool ValidSet(IReadOnlyList<JobPreferences> profiles) =>
        profiles is { Count: <= 20 } && profiles.All(p => p is { Valid: true })
        && profiles.DistinctBy(p => p.Id).Count() == profiles.Count
        && profiles.DistinctBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Count() == profiles.Count;
}
