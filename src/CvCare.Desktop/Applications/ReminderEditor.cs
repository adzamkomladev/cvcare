using System.Globalization;
using CvCare.Desktop.Look;
using CvCare.Domain.Applications;

namespace CvCare.Desktop.Applications;

internal sealed partial class ReminderEditor(ToastState toasts, Action<Func<JobApplication, JobApplication>> save,
    Func<DateOnly> today) : View
{
    private const string FormatDay = "yyyy-MM-dd";
    private static readonly SelectOption[] Kinds = [new("Follow up"), new("Interview")];
    private readonly SelectState _kind = new();
    private readonly TextEditor _day = new();
    private Reminder? _saved;
    private bool _editing;
    public bool Changed { get; private set; }

    public void Show(Reminder? reminder)
    {
        _saved = reminder;
        _day.Value = reminder?.On.ToString(FormatDay, CultureInfo.InvariantCulture) ?? "";
        _kind.Selected = (int)(reminder?.Kind ?? ReminderKind.FollowUp);
        Changed = _editing = false;
    }

    protected override void Render()
    {
        using (Column().Gap(9))
        {
            Text("Next step").AsHeading();
            if (!_editing && _saved is { } current)
            {
                Text($"{current.Name} · {current.When(today())}").Bold().Wrap();
                using (Row().WrapItems().Gap(8))
                {
                    Button("Done", DoneCommand);
                    Button("Reschedule", EditCommand, ButtonKind.Ghost);
                }

                return;
            }

            Text("Reminders appear in Applications while CV Care is open.").Small().Muted().Wrap();
            using (Row().Gap(8).WrapItems())
            {
                Select(_kind, Kinds, ChangeCommand, label: "Reminder type").MinWidth(135).MinHeight(36).Grow();
                TextField(_day, "YYYY-MM-DD", label: "Reminder date").MinWidth(140).MinHeight(36).Grow()
                    .OnChange(ChangeCommand);
            }

            using (Row().Gap(6).WrapItems().ItemsCenter())
            {
                Button("Tomorrow", SuggestCommand(1), ButtonKind.Link);
                Button("In a week", SuggestCommand(7), ButtonKind.Link);
                Button("Save reminder", SetCommand).Disabled(!Changed || string.IsNullOrWhiteSpace(_day.Value));
                if (_editing || Changed)
                {
                    Button("Cancel", CancelCommand, ButtonKind.Ghost);
                }
            }
        }
    }

    [Command]
    private void Change() => Changed = true;

    [Command]
    private void Edit() => _editing = true;

    [Command]
    private void Cancel() => Show(_saved);

    [Command]
    private void Suggest(int days)
    {
        _day.Value = today().AddDays(days).ToString(FormatDay, CultureInfo.InvariantCulture);
        Change();
    }

    [Command]
    private void Done() => save(job => job with { Next = null });

    [Command]
    private void Set()
    {
        if (!DateOnly.TryParseExact(_day.Value.Trim(), FormatDay, CultureInfo.InvariantCulture, DateTimeStyles.None, out var on))
        {
            toasts.Show("Use a date like 2027-04-23.", NoticeKind.Warning);
            return;
        }

        Reminder reminder = new((ReminderKind)_kind.Selected, on);
        if (reminder == _saved)
        {
            Show(_saved);
            return;
        }

        save(job => job.Closed ? job : job with { Next = reminder });
    }
}
