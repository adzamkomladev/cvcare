using System.Globalization;

namespace CvCare.Domain.Common;

/// <summary>A span of whole months, as CVs give them. No <see cref="End"/> means it is still going on.</summary>
public readonly record struct Period(DateOnly Start, DateOnly? End)
{
    private const string MonthFormat = "yyyy-MM";

    public bool IsCurrent => End is null;

    public override string ToString() => $"{Label(Start)} – {(End is { } end ? Label(end) : "Present")}";

    /// <summary>Reads two <c>yyyy-MM</c> months; an empty end is "present". Null when either can't be read, or the
    /// end comes before the start.</summary>
    public static Period? TryParse(string start, string end)
    {
        if (ParseMonth(start) is not { } from)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(end))
        {
            return new Period(from, null);
        }

        return ParseMonth(end) is { } to && to >= from ? new Period(from, to) : null;
    }

    public static string MonthText(DateOnly month) => month.ToString(MonthFormat, CultureInfo.InvariantCulture);

    private static DateOnly? ParseMonth(string text) =>
        DateOnly.TryParseExact(
            text.Trim(), MonthFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly month)
            ? month
            : null;

    private static string Label(DateOnly month) => month.ToString("MMM yyyy", CultureInfo.InvariantCulture);
}
