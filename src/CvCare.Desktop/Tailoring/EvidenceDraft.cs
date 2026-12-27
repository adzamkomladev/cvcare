using CvCare.Application.Tailoring;
using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Tailoring;

/// <summary>What the user adds for one requirement. It is saved by itself, and can be changed or taken back until the CV
/// is tailored again. It keeps the role ids with the options shown, even if the profile changes.</summary>
internal sealed class EvidenceDraft(CareerProfile profile)
{
    private readonly FactId[] _roles = [.. profile.Roles.Select(role => role.Id)];
    private (int Place, string Text) _kept;

    public SelectOption[] Places { get; } =
    [
        .. profile.Roles.Select(role => (SelectOption)$"{role.Title} at {role.Employer} ({role.Period})"),
        "Additional experience",
    ];

    public SelectState Place { get; } = new() { Selected = profile.Roles.Count > 1 ? -1 : 0 };
    public TextEditor Text { get; } = new() { Multiline = true };

    /// <summary>What is in the profile for it, or null while it has never been saved.</summary>
    public EvidenceUpdate? Saved { get; private set; }

    /// <summary>Whether its words are being written, rather than shown as saved.</summary>
    public bool Editing { get; private set; } = true;

    /// <summary>Whether the profile is being changed for it. Nothing else happens to it meanwhile.</summary>
    public bool Storing { get; set; }

    public string? Problem { get; set; }
    public bool Ready => !Storing && Place.Selected >= 0 && !string.IsNullOrWhiteSpace(Text.Value);

    /// <summary>Whether there is something typed that would be lost.</summary>
    public bool Unsaved => Editing && !string.IsNullOrWhiteSpace(Text.Value);

    /// <param name="replaced">What it put there before, which this takes the place of.</param>
    public EvidenceResult AddTo(CareerProfile current, IReadOnlySet<FactId> replaced) =>
        new AdditionalEvidence(Place.Selected == _roles.Length ? null : _roles[Place.Selected], Text.Value)
            .AddTo(current, replaced);

    public void Edit() => Editing = true;

    /// <param name="text">What was saved. More may have been typed meanwhile, and then it stays open.</param>
    public void Keep(EvidenceUpdate update, int place, string text)
    {
        (Saved, Editing, Problem) = (update, Text.Value != text || Place.Selected != place, null);
        _kept = (place, text);
    }

    /// <summary>Goes back to what was saved. False if nothing was.</summary>
    public bool Restore()
    {
        (Editing, Problem) = (Saved is null, null);
        if (Saved is not null)
        {
            (Place.Selected, Text.Value) = _kept;
        }

        return Saved is not null;
    }
}
