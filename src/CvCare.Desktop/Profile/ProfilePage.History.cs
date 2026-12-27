using CvCare.Desktop.Components;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Profile;

/// <summary>The part of the page that lists roles and education.</summary>
public sealed partial class ProfilePage
{
    private void Roles()
    {
        using (Bar("Newest first. What you did in each role is what your CVs are built from."))
        {
            Button(Icons.Plus, "Add a role", AddRoleCommand);
        }

        if (_form.Roles.Count == 0)
        {
            using (Empty(Symbols.Briefcase, "No roles yet", "Add the jobs you've had, and a few things you did in each."))
            {
            }
        }

        foreach (RoleForm role in _form.Roles)
        {
            using (Card(Axis.Column, id: role.Id.Value).AsPanel().MaxWidth(PageWidth))
            {
                using (CardTitle(role.Title.Value, "New role", role.Employer.Value))
                {
                    Button(Symbols.Bin, RemoveRoleCommand(role), ButtonKind.Ghost, label: $"Remove role {role.Title.Value}")
                        .Tooltip("Remove this role");
                }

                using (Pair("title"))
                {
                    Input("Job title", role.Title, error: role.TitleError);
                    Input("Employer", role.Employer, error: role.EmployerError);
                }

                PeriodFields(role.Period, role.Location);
                Lines("What you did", role.Achievements, "One thing a line, with numbers where you have them");
            }
        }
    }

    private void Education()
    {
        using (Bar("Degrees, certificates and courses worth naming."))
        {
            Button(Icons.Plus, "Add a qualification", AddEducationCommand);
        }

        if (_form.Education.Count == 0)
        {
            using (Empty(Symbols.CheckedSheet, "No qualifications yet", "Add one, or leave this out: a CV can do without."))
            {
            }
        }

        foreach (EducationForm entry in _form.Education)
        {
            using (Card(Axis.Column, id: entry.Id.Value).AsPanel().MaxWidth(PageWidth))
            {
                using (CardTitle(entry.Qualification.Value, "New qualification", entry.Institution.Value))
                {
                    Button(
                        Symbols.Bin,
                        RemoveEducationCommand(entry),
                        ButtonKind.Ghost,
                        label: $"Remove qualification {entry.Qualification.Value}")
                        .Tooltip("Remove this qualification");
                }

                Input("Qualification", entry.Qualification, error: entry.QualificationError);
                PeriodFields(entry.Period, entry.Institution, "Institution");
            }
        }
    }

    private Container<Command> Bar(string about)
    {
        Container<Command> bar = Row(id: "bar").Gap(16).ItemsCenter().MaxWidth(PageWidth);
        Text(about).Muted().Wrap().Grow();
        return bar;
    }

    private Container<Command> CardTitle(string title, string untitled, string under)
    {
        Container<Command> bar = Row(id: "title bar").Gap(12).ItemsStart();
        using (Column().Grow().Gap(2))
        {
            Text(title.Length > 0 ? title : untitled).AsHeading();
            if (under.Length > 0)
            {
                Text(under).Small().Muted().Wrap();
            }
        }

        return bar;
    }

    private void PeriodFields(PeriodForm period, TextEditor beside, string besideLabel = "Location")
    {
        using (Pair("period"))
        {
            Input(besideLabel, beside);
            Input("From", period.Start, hint: "Like 2021-03", error: period.Error);
            Input("To", period.End, hint: "Empty if you're still there");
        }
    }

    [Command]
    private void AddRole()
    {
        _form.Roles.Insert(0, new RoleForm());
        Edited();
    }

    [Command]
    private void RemoveRole(RoleForm role)
    {
        _form.Roles.Remove(role);
        Edited();
    }

    [Command]
    private void AddEducation()
    {
        _form.Education.Insert(0, new EducationForm());
        Edited();
    }

    [Command]
    private void RemoveEducation(EducationForm entry)
    {
        _form.Education.Remove(entry);
        Edited();
    }
}
