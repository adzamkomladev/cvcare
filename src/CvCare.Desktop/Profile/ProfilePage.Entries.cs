using CvCare.Desktop.Look;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Profile;

/// <summary>The parts of the page that list things: roles, education and whatever else. One entry is open at a
/// time.</summary>
public sealed partial class ProfilePage
{
    private static readonly string[] Presets =
        ["Languages", "Projects", "Open Source", "Certifications", "Publications", "Volunteering", "Speaking", "Awards", "Custom"];

    private object? _open;

    private void Roles()
    {
        using (Entries("Newest first. What you did in each role is what your CVs are built from."))
        {
            Button(Icons.Plus, "Add a role", AddRoleCommand).AlignSelf(Align.Start);
            if (_form.Roles.Count == 0)
            {
                Empty(Symbols.Briefcase, "No roles yet", "Add the jobs you've had, and a few things you did in each.").Dispose();
            }

            foreach (RoleForm role in _form.Roles)
            {
                using (Entry(role, role.Id.Value, role.Title.Value, "New role", role.Employer.Value))
                {
                    if (_open == role)
                    {
                        using (Fields())
                        {
                            using (Pair("title"))
                            {
                                Input("Job title", role.Title, error: role.TitleError);
                                Input("Employer", role.Employer, error: role.EmployerError);
                            }

                            PeriodFields(role.Period, "Location", role.Location);
                            Lines("What you did", role.Achievements, "One thing a line, with numbers where you have them");
                            Button(Symbols.Bin, "Remove this role", RemoveCommand(role), ButtonKind.Ghost);
                        }
                    }
                }
            }
        }
    }

    private void Education()
    {
        using (Entries("Degrees, certificates and courses worth naming."))
        {
            Button(Icons.Plus, "Add a qualification", AddEducationCommand).AlignSelf(Align.Start);
            if (_form.Education.Count == 0)
            {
                Empty(Symbols.CheckedSheet, "No qualifications yet", "Add one, or leave this out: a CV can do without.").Dispose();
            }

            foreach (EducationForm entry in _form.Education)
            {
                using (Entry(entry, entry.Id.Value, entry.Qualification.Value, "New qualification", entry.Institution.Value))
                {
                    if (_open == entry)
                    {
                        using (Fields())
                        {
                            Input("Qualification", entry.Qualification, error: entry.QualificationError);
                            PeriodFields(entry.Period, "Institution", entry.Institution);
                            Button(Symbols.Bin, "Remove this qualification", RemoveCommand(entry), ButtonKind.Ghost);
                        }
                    }
                }
            }
        }
    }

    private void Sections()
    {
        using (Entries("Whatever else belongs on your CV."))
        {
            using (Row(id: "presets").Gap(8).WrapItems())
            {
                foreach (string title in Presets)
                {
                    Button(Icons.Plus, title, AddSectionCommand(title), id: title);
                }
            }

            foreach (SectionForm section in _form.Sections)
            {
                using (Entry(section, section.Id.Value, section.Title.Value, "New section", ""))
                {
                    if (_open == section)
                    {
                        using (Fields())
                        {
                            Input("Section title", section.Title, error: section.Error);
                            Lines("Entries", section.Entries, "One a line");
                            Button(Symbols.Bin, "Remove this section", RemoveCommand(section), ButtonKind.Ghost);
                        }
                    }
                }
            }
        }
    }

    private Container<Command> Entries(string about)
    {
        Container<Command> entries = Column(id: "entries").Gap(12).FillWidth().MaxWidth(PageWidth);
        Text(about).Muted().Wrap();
        return entries;
    }

    private Container<Command> Entry(object form, string id, string title, string untitled, string about)
    {
        Container<Command> entry = Column(id: id).FillWidth().Pad(8).Border(1, Colors.Border)
            .Fill(Colors.Surface).Radius(Colors.CardRadius).Clip();
        FoldHead(title.Length > 0 ? title : untitled, about, _open == form, OpenCommand(form));
        return entry;
    }

    private Container<Command> Fields() => Column(id: "fields").Gap(18).PadX(12).PadTop(12).PadBottom(12);

    private void PeriodFields(PeriodForm period, string besideLabel, TextEditor beside)
    {
        using (Pair("period"))
        {
            Input(besideLabel, beside);
            Input("From", period.Start, hint: "Like 2021-03", error: period.Error);
            Input("To", period.End, hint: "Empty if you're still there");
        }
    }

    [Command]
    private void Open(object form) => _open = _open == form ? null : form;

    [Command]
    private void AddRole()
    {
        RoleForm role = new();
        _form.Roles.Insert(0, role);
        Added(role);
    }

    [Command]
    private void AddEducation()
    {
        EducationForm entry = new();
        _form.Education.Insert(0, entry);
        Added(entry);
    }

    [Command]
    private void AddSection(string title)
    {
        SectionForm section = new(new ProfileSection(title == "Custom" ? "" : title, []));
        _form.Sections.Add(section);
        Added(section);
    }

    private void Added(object form)
    {
        _open = form;
        Touched();
    }

    [Command]
    private void Remove(object form)
    {
        _form.Remove(form);
        Touched();
    }
}
