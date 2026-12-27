using CvCare.Desktop.Components;

namespace CvCare.Desktop.Profile;

/// <summary>The part of the page that lists roles and education.</summary>
public sealed partial class ProfilePage
{
    private void Roles()
    {
        using (Card(Axis.Column).AsPanel())
        {
            Text("Experience").Heading();
            foreach (RoleForm role in _form.Roles)
            {
                RoleFields(role);
            }

            Button("Add a role", AddRoleCommand);
        }
    }

    private void RoleFields(RoleForm role)
    {
        using (Column(id: role.Id.Value).Gap(12))
        {
            using (Pair("title"))
            {
                Input("Job title", role.Title, error: role.TitleError);
                Input("Employer", role.Employer, error: role.EmployerError);
            }

            PeriodFields(role.Period, role.Location);
            Lines("What you did", role.Achievements, "One thing a line, with numbers where you have them");
            Button("Remove this role", RemoveRoleCommand(role), ButtonKind.Link, label: $"Remove role {role.Title.Value}");
            Divider();
        }
    }

    private void Education()
    {
        using (Card(Axis.Column).AsPanel())
        {
            Text("Education").Heading();
            foreach (EducationForm entry in _form.Education)
            {
                using (Column(id: entry.Id.Value).Gap(12))
                {
                    Input("Qualification", entry.Qualification, error: entry.QualificationError);
                    PeriodFields(entry.Period, entry.Institution, "Institution");
                    Button(
                        "Remove this qualification",
                        RemoveEducationCommand(entry),
                        ButtonKind.Link,
                        label: $"Remove qualification {entry.Qualification.Value}");
                    Divider();
                }
            }

            Button("Add a qualification", AddEducationCommand);
        }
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
        _edited = true;
    }

    [Command]
    private void RemoveRole(RoleForm role)
    {
        _form.Roles.Remove(role);
        _edited = true;
    }

    [Command]
    private void AddEducation()
    {
        _form.Education.Insert(0, new EducationForm());
        _edited = true;
    }

    [Command]
    private void RemoveEducation(EducationForm entry)
    {
        _form.Education.Remove(entry);
        _edited = true;
    }
}
