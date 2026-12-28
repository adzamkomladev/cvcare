using CvCare.Domain.Common;
using CvCare.Domain.Evidence;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Tailoring;

internal sealed partial class ModelChoice
{
    private readonly HashSet<FactId> _excluded = [];
    private bool _excludeSummary;
    private bool _review;
    private CareerProfile? _displayed;
    private (Fact Fact, string Label)[] _labels = [];

    public CareerProfile SelectedProfile(CareerProfile profile)
    {
        if (Offline || (_excluded.Count == 0 && !_excludeSummary))
        {
            return profile;
        }

        return profile with
        {
            Summary = _excludeSummary ? "" : profile.Summary,
            Roles = [.. profile.Roles.Where(role => !_excluded.Contains(role.Id)).Select(role => role with
            {
                Achievements = [.. role.Achievements.Where(item => !_excluded.Contains(item.Id))],
            })],
            Education = [.. profile.Education.Where(entry => !_excluded.Contains(entry.Id))],
            Skills = [.. profile.Skills.Where(skill => !_excluded.Contains(skill.Id))],
            Sections = [.. profile.Sections.Select(section => section with
            {
                Entries = [.. section.Entries.Where(item => !_excluded.Contains(item.Id))],
            }).Where(section => section.Entries.Count > 0)],
        };
    }

    private void Sharing()
    {
        Button(_review ? "Hide sharing details" : "Review what will be sent", ReviewCommand, ButtonKind.Link);
        if (!_review)
        {
            if (_excluded.Count > 0 || _excludeSummary)
            {
                Text("Some profile facts are excluded.").Small().Muted();
            }

            return;
        }

        Text($"The advert and checked items go to {Connection.Provider}. Unchecked items stay out of this CV.").Small().Wrap();
        Text("Contact fields stay local. Check the text for personal details.").Small().Wrap();
        CareerProfile profile = workspace.Profile;
        if (profile.Summary.Length > 0)
        {
            Checkbox(profile.Summary, !_excludeSummary, SummaryCommand, id: "profile-summary");
        }

        if (!ReferenceEquals(_displayed, profile))
        {
            _displayed = profile;
            _labels = [.. FactBook.From(profile).All.Select(fact =>
                (fact, fact is EntryFact entry ? $"{entry.Section} · {entry.Text}" : fact.Text))];
        }

        foreach ((Fact fact, string label) in _labels)
        {
            bool disabled = fact is AchievementFact achievement && _excluded.Contains(achievement.Role.Id);
            Checkbox(label, !disabled && !_excluded.Contains(fact.Id), IncludeCommand(fact.Id.Value), id: fact.Id.Value)
                .Disabled(disabled);
        }
    }

    [Command]
    private void Review() => _review = !_review;

    [Command]
    private void Summary() => _excludeSummary = !_excludeSummary;

    [Command]
    private void Include(string value)
    {
        FactId id = FactId.From(value);
        if (!_excluded.Add(id))
        {
            _excluded.Remove(id);
        }
    }
}
