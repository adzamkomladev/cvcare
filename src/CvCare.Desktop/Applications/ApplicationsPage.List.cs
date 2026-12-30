using CvCare.Application.Ports;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Applications;

namespace CvCare.Desktop.Applications;

/// <summary>The part of the page that lists the applications and narrows them down.</summary>
public sealed partial class ApplicationsPage
{
    /// <summary>The window's width below which a row has no room for its date.</summary>
    private const float Tight = 680;

    private readonly TextEditor _search = new();
    private ApplicationStatus? _filter;
    private const int PageSize = 40;
    private int _show = PageSize;

    private void List()
    {
        bool none = workspace.Applications.Count == 0;
        using (Header("Applications", "Track your progress and revisit the CV you sent for each role."))
        {
            if (!none)
            {
                Button("Outcomes", OutcomesCommand);
                Button(Icons.Plus, "New application", NewCommand, ButtonKind.Primary).Bold();
            }
        }

        using (Body("applications", gap: 20))
        {
            if (workspace.HistoryLoading)
            {
                Spinner(label: "Opening saved applications");
                return;
            }

            foreach (string problem in workspace.ApplicationProblems)
            {
                Banner(NoticeKind.Warning, problem).Id(problem);
            }

            Attention();
            if (none)
            {
                using (Sheet("first"))
                using (Empty(Symbols.Briefcase, "Your first application", "Start with a vacancy link or paste a job description. Save the result to track it here."))
                {
                    Button(Icons.Plus, "Tailor your first CV", NewCommand, ButtonKind.Primary).Bold();
                }

                return;
            }

            Filters();
            using (Column(id: "list", role: Role.List, label: "Applications").Gap(10))
            {
                int shown = 0;
                foreach (ApplicationSummary application in workspace.Applications.Where(IsShown))
                {
                    if (shown++ == _show)
                    {
                        Button("Show more applications", MoreCommand, id: "more").AlignSelf(Align.Start);
                        break;
                    }

                    Application(application);
                }

                if (shown == 0)
                {
                    Text("No applications match.").Muted().PadX(12);
                }
            }
        }
    }

    private void Filters()
    {
        using (Row(id: "filters").Gap(12).ItemsCenter().WrapItems())
        {
            using (CurrentUi.Options("Show").Grow())
            {
                Segment($"All {workspace.Applications.Count}", _filter is null, FilterCommand(null), id: "All");
                foreach (ApplicationStatus status in Enum.GetValues<ApplicationStatus>())
                {
                    int count = workspace.Applications.Count(application => application.Status == status);
                    if (count > 0)
                    {
                        Segment($"{status} {count}", _filter == status, FilterCommand(status), id: (int)status);
                    }
                }
            }

            SearchField(_search, "Search role or company").Width(240).MinHeight(36).OnChange(SearchedCommand);
        }
    }

    private void Application(ApplicationSummary application)
    {
        string id = application.Id.Value;
        string title = application.Title;
        using (Row(id: id, role: Role.ListItem).Gap(4).ItemsCenter().PadEnd(8).Radius(Colors.CardRadius)
            .Fill(Colors.Surface).Border(1, Colors.Border).HoverFill(Colors.Well))
        {
            using (Row(role: Role.Button, label: $"Open the CV for {title}").OnClick(OpenCommand(id)).Grow().MinWidth(0)
                .Gap(16).ItemsCenter().PadX(12).PadY(14).Radius(Colors.CardRadius))
            {
                CurrentUi.Score(application.Score, Rings.Small);
                using (Column().Grow().MinWidth(0).Gap(2))
                {
                    Text(title).Bold().Ellipsis();
                    Text(application.Company).Small().Muted().Ellipsis();
                    if (application.Next is { } step)
                    {
                        Text($"{step.Name} · {step.When(_listedOn)}").Small().Ellipsis();
                    }
                }

                if (application.Layout is { } layout && !Below(1080))
                {
                    Text(layout).Small().Muted().MaxWidth(128).Ellipsis();
                }

                if (!Below(Tight))
                {
                    Text($"{application.CreatedAt.LocalDateTime:d MMM yyyy}").Small().Muted();
                }

                Badge(application.Status.ToString(), application.Status.Kind);
            }

            Button(Symbols.Bin, AskDeleteCommand(id), ButtonKind.Ghost, label: $"Delete {title}").Tooltip("Delete").ShowOnHover();
        }
    }

    private bool IsShown(ApplicationSummary application)
    {
        string sought = _search.Value.Trim();
        return (_filter is null || application.Status == _filter)
            && (application.Title.Contains(sought, StringComparison.CurrentCultureIgnoreCase)
                || application.Company.Contains(sought, StringComparison.CurrentCultureIgnoreCase));
    }

    [Command]
    private void Filter(ApplicationStatus? status) => (_filter, _show) = (status, PageSize);

    [Command]
    private void More() => _show += PageSize;

    // The list reads what was typed. The command is what makes it render again.
    [Command]
    private void Searched() => _show = PageSize;
}
