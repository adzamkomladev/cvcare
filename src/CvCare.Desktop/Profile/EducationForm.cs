using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Profile;

/// <summary>A qualification as it is being typed.</summary>
internal sealed class EducationForm(Education? saved = null)
{
    public FactId Id { get; } = saved?.Id ?? FactId.New();

    public TextEditor Qualification { get; } = new() { Value = saved?.Qualification ?? "" };

    public TextEditor Institution { get; } = new() { Value = saved?.Institution ?? "" };

    public PeriodForm Period { get; } = new(saved?.Period);

    public string? QualificationError { get; private set; }

    public bool HasError => (QualificationError ?? Period.Error) is not null;

    /// <summary>The qualification, or null with the errors set. Its dates may be left out.</summary>
    public Education? Read()
    {
        QualificationError = FormText.Required(Qualification, "Enter the qualification");
        Period? period = Period.Read(required: false);
        return HasError ? null : new Education(Id, FormText.Of(Qualification), FormText.Of(Institution), period);
    }
}
