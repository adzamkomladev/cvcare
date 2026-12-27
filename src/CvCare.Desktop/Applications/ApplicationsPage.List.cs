using CvCare.Desktop.Look;
using CvCare.Domain.Applications;

namespace CvCare.Desktop.Applications;

/// <summary>The part of the page that lists the applications and narrows them down.</summary>
public sealed partial class ApplicationsPage
{
    /// <summary>The window's width below which the columns no longer fit, and each application is a card.</summary>
    private const float NoTable = 680;

    private readonly TextEditor _search = new();
    private readonly TableState _table = new(
        new TableColumn("Role and company", 220, Sortable: false, Share: 1),
        new TableColumn("Added", 120, Sortable: false),
        new TableColumn("Status", 130, Sortable: false),
        new TableColumn("Actions", 190, MinWidth: 190, Sortable: false, Align: TextAlign.End))
    {
        RowHeight = 68,
        FitRows = true,
        Selectable = false,
    };

    private ApplicationStatus? _filter;

    private void List()
    {
        using (Header("Applications", "Every job you've gone after, with the CV you made for it."))
        {
            if (workspace.Applications.Count > 0)
            {
                Button(Icons.Plus, "New application", NewCommand, ButtonKind.Primary).Bold();
            }
        }

        using (Body("applications"))
        {
            foreach (string problem in workspace.ApplicationProblems)
            {
                Banner(NoticeKind.Warning, problem).Id(problem);
            }

            if (workspace.Applications.Count == 0)
            {
                using (Empty(Symbols.Briefcase, "Nothing here yet", "Tailor a CV to a job, then save it to keep track of how it goes."))
                {
                    Button(Icons.Plus, "Tailor your first CV", NewCommand, ButtonKind.Primary).Bold();
                }

                return;
            }

            Filters();
            JobApplication[] shown = [.. workspace.Applications.Where(IsShown)];
            if (shown.Length == 0)
            {
                Text("No applications match.").Muted();
                return;
            }

            if (Below(NoTable))
            {
                foreach (JobApplication application in shown)
                {
                    using (Card(Axis.Column, id: application.Id.Value).Pad(16).Gap(12))
                    {
                        Job(application);
                        using (Row().Gap(8).ItemsCenter())
                        {
                            Status(application);
                            Spacer();
                            Actions(application);
                        }
                    }
                }

                return;
            }

            using (Card(Axis.Column, id: "table").Pad(0).PadTop(4).Clip())
            {
                using (Container<Command> list = Table(_table, shown.Length))
                {
                    foreach (int row in list.RowsOnScreen)
                    {
                        using (TableRow(_table, row, id: shown[row].Id.Value))
                        {
                            Job(shown[row]);
                            Text($"{shown[row].CreatedAt.LocalDateTime:d MMM yyyy}").Muted();
                            Status(shown[row]);
                            Actions(shown[row]);
                        }
                    }
                }
            }
        }
    }

    private void Filters()
    {
        using (Row(id: "filters").Gap(12).ItemsCenter().WrapItems())
        {
            using (Row(role: Role.Group, label: "Show").Gap(6).WrapItems().Grow())
            {
                Filter("All", null, workspace.Applications.Count);
                foreach (ApplicationStatus status in Enum.GetValues<ApplicationStatus>())
                {
                    int count = workspace.Applications.Count(application => application.Status == status);
                    if (count > 0)
                    {
                        Filter(status.ToString(), status, count);
                    }
                }
            }

            SearchField(_search, "Search role or company").Width(240).MinHeight(36).OnChange(SearchedCommand);
        }
    }

    private void Filter(string name, ApplicationStatus? status, int count) =>
        Button($"{name} ({count})", FilterByCommand(status), _filter == status ? ButtonKind.Primary : ButtonKind.Standard)
            .Id(name).PadX(12).PadY(5).Radius(999).Small();

    private void Job(JobApplication application)
    {
        using (Column().Gap(2))
        {
            Text(application.Brief.Title).Bold().Ellipsis();
            Text(application.Brief.Company).Small().Muted().Ellipsis();
        }
    }

    private void Status(JobApplication application) =>
        Badge(application.Status.ToString(), application.Status.Kind);

    private void Actions(JobApplication application)
    {
        string id = application.Id.Value;
        using (Row().Gap(4).ItemsCenter().JustifyEnd())
        {
            Button("Open CV", OpenCommand(id), label: $"Open the CV for {application.Brief.Title}");
            Button(Symbols.Bin, AskDeleteCommand(id), ButtonKind.Ghost, label: $"Delete {application.Brief.Title}")
                .Tooltip("Delete");
        }
    }

    private bool IsShown(JobApplication application) =>
        (_filter is null || application.Status == _filter)
        && (application.Brief.Title.Contains(_search.Value.Trim(), StringComparison.CurrentCultureIgnoreCase)
            || application.Brief.Company.Contains(_search.Value.Trim(), StringComparison.CurrentCultureIgnoreCase));

    [Command]
    private void FilterBy(ApplicationStatus? status) => _filter = status;

    // The list reads what was typed. The command is what makes it render again.
    [Command]
    private void Searched()
    {
    }
}
