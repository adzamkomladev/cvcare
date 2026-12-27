using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Tailoring;
using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Tailoring;

/// <summary>Keep the role IDs with the displayed options, even if the profile changes.</summary>
internal sealed class EvidenceDraft(CareerProfile profile)
{
    private readonly FactId[] _roles = [.. profile.Roles.Select(role => role.Id)];

    public SelectOption[] Places { get; } =
    [
        .. profile.Roles.Select(role => (SelectOption)$"{role.Title} at {role.Employer} ({role.Period})"),
        "Additional experience",
    ];

    public SelectState Place { get; } = new() { Selected = profile.Roles.Count > 1 ? -1 : 0 };
    public TextEditor Text { get; } = new() { Multiline = true };

    public bool Ready => Place.Selected >= 0 && !string.IsNullOrWhiteSpace(Text.Value);

    public AdditionalEvidence Read() =>
        new(Place.Selected == _roles.Length ? null : _roles[Place.Selected], Text.Value);
}

internal sealed class Revision(Workspace workspace)
{
    public WritingChoices Writing { get; } = new();
    public Dictionary<string, EvidenceDraft> Drafts { get; } = [];
    public HashSet<FactId> Highlights { get; } = [];
    public Connection? Choice { get; set; }
    public Connection Connection => Choice ?? workspace.Preferences.Connection;
    public Provider Provider => Connection.Provider;
    public bool Changed => Drafts.Values.Any(draft => !string.IsNullOrWhiteSpace(draft.Text.Value));
    public bool Ready => Drafts.Values.All(draft => draft.Ready);
    public bool Busy { get; set; }

    public void Add(string id) => Drafts.TryAdd(id, new EvidenceDraft(workspace.Profile));

    public void Clear()
    {
        Drafts.Clear();
        Highlights.Clear();
    }
}
