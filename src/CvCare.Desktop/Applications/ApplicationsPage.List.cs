using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Applications;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Applications;

/// <summary>The part of the page that lists the applications and narrows them down.</summary>
public sealed partial class ApplicationsPage
{
    /// <summary>The window's width below which a row has no room for its date.</summary>
    private const float Tight = 680;

    private readonly TextEditor _search = new();
    private ApplicationStatus? _filter;

    private void List()
    {
        bool none = workspace.Applications.Count == 0;
        using (Header("Applications", "Every job you've gone after, with the CV you made for it."))
        {
            if (!none)
            {
                Button(Icons.Plus, "New application", NewCommand, ButtonKind.Primary).Bold();
            }
        }

        using (Body("applications", gap: 20))
        {
            foreach (string problem in workspace.ApplicationProblems)
            {
                Banner(NoticeKind.Warning, problem).Id(problem);
            }

            if (none)
            {
                using (Empty(Symbols.Briefcase, "Nothing here yet", "Tailor a CV to a job, then save it to keep track of how it goes."))
                {
                    Button(Icons.Plus, "Tailor your first CV", NewCommand, ButtonKind.Primary).Bold();
                }

                return;
            }

            Filters();
            using (Column(id: "list", role: Role.List, label: "Applications").Gap(2))
            {
                bool any = false;
                foreach (JobApplication application in workspace.Applications.Where(IsShown))
                {
                    any = true;
                    Application(application);
                }

                if (!any)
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

    private void Application(JobApplication application)
    {
        string id = application.Id.Value;
        string title = application.Brief.Title;
        using (Row(id: id, role: Role.ListItem).Gap(4).ItemsCenter().PadEnd(8).Radius(Colors.CardRadius).HoverFill(Colors.Hover))
        {
            using (Row(role: Role.Button, label: $"Open the CV for {title}").OnClick(OpenCommand(id)).Grow().MinWidth(0)
                .Gap(16).ItemsCenter().PadX(12).PadY(14).Radius(Colors.CardRadius))
            {
                TailoredCv cv = application.Cv;
                (int shown, int asked) = (cv.Shown, cv.Matches.Count);
                float whole = Math.Max(asked, 1);
                using (CurrentUi.Ring(42, Format($"{shown} of {asked} asked for are shown"),
                    new Arc(Colors.Warning, shown / whole), new Arc(Colors.Success, cv.ShownInFull / whole)))
                {
                    Text($"{shown}/{asked}").Role(Role.Decoration).Caption().Bold();
                }

                using (Column().Grow().MinWidth(0).Gap(2))
                {
                    Text(title).Bold().Ellipsis();
                    Text(application.Brief.Company).Small().Muted().Ellipsis();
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

    private bool IsShown(JobApplication application)
    {
        string sought = _search.Value.Trim();
        return (_filter is null || application.Status == _filter)
            && (application.Brief.Title.Contains(sought, StringComparison.CurrentCultureIgnoreCase)
                || application.Brief.Company.Contains(sought, StringComparison.CurrentCultureIgnoreCase));
    }

    [Command]
    private void Filter(ApplicationStatus? status) => _filter = status;

    // The list reads what was typed. The command is what makes it render again.
    [Command]
    private void Searched()
    {
    }
}
