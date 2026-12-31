using System.Globalization;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private static readonly SelectOption[] Fields = [.. Enum.GetValues<JobField>().Select(f => new SelectOption(PreferenceRule.Label(f)))];
    private static readonly SelectOption[] Levels = [new("Required"), new("Preferred"), new("Avoid")];
    private static readonly SelectOption[] Modes = [new("Remote"), new("Hybrid"), new("On-site")];
    private static readonly SelectOption[] YesNo = [new("Yes"), new("No")];
    private readonly TextEditor _profileName = new();
    private readonly TextEditor _ruleText = new();
    private readonly TextEditor _exchange = new();
    private readonly SelectState _rule = new();
    private readonly SelectState _importance = new();
    private readonly SelectState _ruleOption = new();
    private readonly List<PreferenceRule> _rules = [];
    private bool _profileEditor;
    private bool _linkCv;
    private bool _showRate;
    private bool _deleting;
    private Guid? _editingId;
    private JobField ChosenField => (JobField)_rule.Selected;

    private void PreferenceEditor()
    {
        using (Sheet("profile-editor", 16))
        {
            Heading(_editingId is null ? "New preferences" : "Edit preferences",
                "Rank jobs on this device. Existing saved searches keep their approved text.");
            TextField(_profileName, "Profile name, e.g. International remote", label: "Profile name").MinHeight(40).FillWidth();
            using (Row().Gap(10).WrapItems().ItemsCenter())
            {
                Select(_rule, Fields, ChangeRuleCommand, label: "Condition").Width(184).MinHeight(38);
                Select(_importance, Levels, TimingCommand, label: "Importance").Width(126).MinHeight(38);
                if (Choices(ChosenField) is { } options)
                {
                    Select(_ruleOption, options, TimingCommand, label: "Condition value").Width(144).MinHeight(38);
                }
                else
                {
                    TextField(_ruleText, Hint(ChosenField), label: "Condition value").MinWidth(165).Grow().MinHeight(38);
                }
                Button("Add condition", AddRuleCommand).Disabled(_rules.Count >= 32);
            }

            if (PreferenceRule.Monetary(ChosenField))
            {
                Text("Include currency, amount and period. For example, USD 60000/year or GHS 15000/month.").Small().Muted().Wrap();
            }
            foreach (var (index, item) in _rules.Index())
            {
                using (Row(id: item.Description).Gap(8).ItemsCenter())
                {
                    Text(item.Description).Wrap().Grow();
                    Button("Remove", RemoveRuleCommand(index), ButtonKind.Ghost, label: $"Remove {item.Description}");
                }
            }

            if (CurrentBasis().Source != CvSource.Imported)
            {
                Checkbox("Link the selected CV to this profile", _linkCv, LinkCvCommand);
            }
            Checkbox("Use a manual exchange rate", _showRate, ShowRateCommand);
            if (_showRate)
            {
                Text("Enter two currency codes and the value of one unit, e.g. GBP USD 1.25.").Small().Wrap();
                TextField(_exchange, "From  To  Rate", label: "Exchange rate").MinHeight(36).FillWidth();
            }

            Rule();
            using (Row().Gap(8).WrapItems().ItemsCenter())
            {
                Button("Save preferences", StoreProfileCommand, ButtonKind.Primary)
                    .Disabled(Busy || _rules.Count == 0 || string.IsNullOrWhiteSpace(_profileName.Value));
                Button("Cancel", CancelProfileCommand).Disabled(Busy);
                if (_editingId is not null)
                {
                    Button(_deleting ? "Confirm deletion" : "Delete profile", DeleteProfileCommand,
                        _deleting ? ButtonKind.Destructive : ButtonKind.Ghost).Disabled(Busy);
                }
            }
        }
    }

    private RankChoice CurrentBasis() => _screen != Screen.Search ? _rank : new(Imported ? CvSource.Imported
        : _selected is not null ? _edited ? CvSource.Edition : CvSource.Tailored
        : _source.Selected == 1 ? CvSource.General : CvSource.Profile, _selected);

    private static SelectOption[]? Choices(JobField field) => field switch
    {
        JobField.Workplace => Modes,
        JobField.Sponsorship or JobField.Relocation or JobField.Disclosed => YesNo,
        _ => null,
    };

    private static string Hint(JobField field) => field switch
    {
        JobField.Eligibility => "Country, e.g. Ghana",
        JobField.Salary or JobField.TotalPay or JobField.BasePay => "USD 60000/year",
        JobField.Employment => "Permanent, contract…",
        JobField.Skill => "Technology, e.g. C#",
        _ => "Exact wording to look for",
    };

    [Command]
    private void EditPreferences() => StartPreferences(ActiveProfile);

    [Command]
    private void NewPreferences() => StartPreferences(null);

    private void StartPreferences(JobPreferences? draft)
    {
        _profileEditor = true;
        _problem = null;
        _editingId = draft?.Id;
        _deleting = false;
        _profileName.Value = draft?.Name ?? "";
        _rules.Clear();
        _rules.AddRange(draft?.Rules ?? []);
        _linkCv = draft?.Basis is not null;
        _showRate = draft?.Conversion is not null;
        _exchange.Value = draft?.Conversion is { } rate
            ? string.Create(CultureInfo.InvariantCulture, $"{rate.From} {rate.To} {rate.Factor}") : "";
        _rule.Selected = _importance.Selected = 0;
        ChangeRule();
    }

    [Command]
    private void ChangeRule()
    {
        _ruleOption.Selected = 0;
        _ruleText.Value = "";
    }

    [Command]
    private void AddRule()
    {
        string value = Choices(ChosenField) is null ? _ruleText.Value.Trim() : ChosenField == JobField.Workplace
            ? _ruleOption.Selected switch { 0 => "Remote", 1 => "Hybrid", _ => "On-site" } : _ruleOption.Selected == 0 ? "Yes" : "No";
        PreferenceRule item = new(ChosenField, (ImportanceLevel)_importance.Selected, value);
        if (!item.Valid || _rules.Any(r => r.Field == ChosenField && AdvertEvidence.Equal(r.Value, value)))
        {
            _problem = "Enter a valid, distinct condition up to 100 characters. Pay needs a currency code, amount and period.";
            return;
        }

        _rules.Add(item);
        _problem = null;
        ChangeRule();
    }

    [Command]
    private void RemoveRule(int index) => _rules.RemoveAt(index);

    [Command]
    private void LinkCv() => _linkCv = !_linkCv;

    [Command]
    private void ShowRate() => _showRate = !_showRate;

    [Command]
    private void CancelProfile()
    {
        _profileEditor = false;
        _problem = null;
    }
}
