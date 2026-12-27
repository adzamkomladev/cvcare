using CvCare.Domain.Common;

namespace CvCare.Desktop.Profile;

/// <summary>A start and an end month as they are being typed.</summary>
internal sealed class PeriodForm(Period? saved)
{
    public TextEditor Start { get; } = new() { Value = saved is { } period ? Period.MonthText(period.Start) : "" };

    public TextEditor End { get; } = new() { Value = saved?.End is { } end ? Period.MonthText(end) : "" };

    public string? Error { get; private set; }

    /// <summary>The period, or null: with <see cref="Error"/> set unless it was rightly left out.</summary>
    public Period? Read(bool required)
    {
        Error = null;
        if (!required && FormText.IsBlank(Start) && FormText.IsBlank(End))
        {
            return null;
        }

        Period? period = Period.TryParse(Start.Value, End.Value);
        Error = period is null ? "Use year-month, like 2021-03, with the end after the start" : null;
        return period;
    }
}
