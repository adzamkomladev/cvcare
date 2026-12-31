using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private readonly SelectState _preference = new();
    private SelectOption[] _profileOptions = [];
    private IReadOnlyList<JobPreferences> _profiles = [];
    private Guid? _activeProfile;
    private string _sharedConditions = "";
    private bool _sharePanel;
    private bool _hideConflicts;
    private JobPreferences? ActiveProfile => workspace.Preferences.JobProfiles.FirstOrDefault(p => p.Id == _activeProfile);

    private void PreferencePicker(bool search = false)
    {
        if (_profileOptions.Length == 0 || !ReferenceEquals(_profiles, workspace.Preferences.JobProfiles))
        {
            _profiles = workspace.Preferences.JobProfiles;
            _profileOptions = [new("No preferences"), .. _profiles.Select(p => new SelectOption(p.Name)), new("New profile…")];
            _preference.Selected = _profiles.ToList().FindIndex(p => p.Id == _activeProfile) + 1;
        }

        using (Row().Gap(8).ItemsCenter().WrapItems())
        {
            if (_profiles.Count > 0)
            {
                Select(_preference, _profileOptions, PickProfileCommand, label: "Preference profile")
                    .Width(191).MinHeight(36).Disabled(Busy);
            }
            if (search || _insights || _profiles.Count == 0)
            {
                Button(ActiveProfile is null ? "Job preferences" : "Edit preferences", EditPreferencesCommand,
                    ButtonKind.Link).Disabled(Busy);
            }
            if (search && ActiveProfile is not null)
            {
                Button(_sharePanel ? "Done" : "Choose what to share", ShareRulesCommand, ButtonKind.Ghost).Disabled(Busy);
            }
        }

        if (!search)
        {
            return;
        }
        if (_sharePanel && ActiveProfile is { } profile)
        {
            Text("Only ticked conditions join the provider request. Saved searches keep this exact text.").Small().Muted().Wrap();
            foreach (var (i, rule) in profile.Rules.Index())
            {
                using (Column(id: i))
                {
                    Checkbox(rule.Description, _sharedConditions.Split('\n').Contains(rule.Description),
                        ShareRuleCommand(rule)).Disabled(Busy);
                }
            }
        }
        if (_sharedConditions.Length > 0)
        {
            Text("Included in search").Small().Bold();
            Text(_sharedConditions).Small().Wrap();
            Button("Remove shared conditions", PrivateRulesCommand).AlignSelf(Align.Start).Disabled(Busy);
        }
        else if (ActiveProfile is not null)
        {
            Text("Preferences stay on this device.").Small().Muted();
        }
    }

    private void SharedCriteria(SearchSpec spec)
    {
        if (spec.SharedConditions.Length > 0)
        {
            Text("Shared conditions").Small().Bold();
            Text(spec.SharedConditions).Small().Wrap();
        }
    }

    [Command]
    private void HideConflicts()
    {
        _hideConflicts = !_hideConflicts;
        _listed = null;
    }

    [Command]
    private void ShareRules() => _sharePanel = !_sharePanel;

    [Command]
    private void ShareRule(PreferenceRule rule)
    {
        var existing = _sharedConditions.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        _sharedConditions = string.Join('\n', existing.Contains(rule.Description)
            ? existing.Where(t => t != rule.Description) : existing.Append(rule.Description));
    }

    [Command]
    private void PrivateRules() => _sharedConditions = "";

    [Command]
    private async void PickProfile()
    {
        if (_preference.Selected == _profiles.Count + 1)
        {
            _profileOptions = [];
            StartPreferences(null);
            return;
        }
        var choice = _profiles.ElementAtOrDefault(_preference.Selected - 1);
        await SelectProfileAsync(choice);
    }

    private async Task SelectProfileAsync(JobPreferences? choice)
    {
        _activeProfile = choice?.Id;
        _profiles = [];
        _sharePanel = false;
        _sharedConditions = "";
        _hideConflicts = false;
        _listed = null;
        if (choice?.Basis is not { } basis)
        {
            return;
        }

        if (_screen != Screen.Search)
        {
            _rank = new(basis, choice.CvId);
            if (choice.CvId is { } id)
            {
                await LoadRankAsync(id);
            }
            _listed = null;
            return;
        }

        RefreshSources();
        int index = workspace.Applications.ToList().FindIndex(a => a.Id == choice.CvId);
        if (choice.CvId is not null && index < 0 || basis == CvSource.General && _general is null)
        {
            _problem = "The linked CV is unavailable. Choose the CV you want to use.";
            return;
        }
        _source.Selected = index >= 0 ? index + FirstJob : basis == CvSource.General ? 1 : 0;
        await SelectSourceAsync();
        if (basis == CvSource.Edition && Application?.Edition is not null)
        {
            Edition();
        }
    }
}
