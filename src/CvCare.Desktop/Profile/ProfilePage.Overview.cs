using CvCare.Desktop.Look;
using CvCare.Domain.Profiles;
using Role = CushtyUI.Role;

namespace CvCare.Desktop.Profile;

public sealed partial class ProfilePage
{
    private bool _editing;
    private bool Overview => _part == Part.About && !_editing && !_edited && _missing.Count == 0;

    private void ProfileOverview()
    {
        CareerProfile profile = workspace.Profile;
        ContactDetails contact = profile.Contact;
        using (Sheet("identity", 18))
        {
            using (Row().ItemsCenter().Gap(16))
            {
                if (!Below(620))
                {
                    using (Row().Size(62).Radius(31).Center().KeepSize().Fill(Colors.App<Shades>().AccentSoft))
                    {
                        Text(Initials).AsTitle().FontSize(23).TextColor(Colors.AccentText);
                    }
                }

                using (Column().Share().Gap(4))
                {
                    Text(contact.FullName).AsTitle().FontSize(23);
                    Text(profile.Headline).Wrap().Muted();
                }

                Button(Symbols.Pencil, "Edit details", EditDetailsCommand).MinHeight(35);
            }

            using (Row().Gap(16).WrapItems())
            {
                Contact("email", Symbols.Mail, contact.Email);
                Contact("place", Symbols.Pin, contact.Location);
                Contact("phone", Symbols.Person, contact.Phone);
                Contact("site", Symbols.Cloud, contact.Website);
            }

            Rule();
            Text(profile.Summary).Wrap().FontSize(15).LineHeight(1.55f);
        }

        bool stacked = Below(1020);
        using (Row().Gap(18).Direction(stacked ? Axis.Column : Axis.Row).FillWidth())
        {
            using (Column().Share(stacked ? 0 : 6).FillWidth(stacked).Gap(16))
            {
                if (profile.Roles.Count > 0)
                {
                    ExperienceList(profile);
                }

                foreach ((int index, ProfileSection section) in profile.Sections.Index())
                {
                    using (Column(id: index))
                    using (Sheet("extra", 10))
                    {
                        OverviewTitle(section.Title, Part.More);
                        foreach (var entry in section.Entries)
                        {
                            Text(entry.Text).Id(entry.Id.Value).Wrap().LineHeight(1.45f);
                        }
                    }
                }
            }

            using (Column().Share(stacked ? 0 : 4).FillWidth(stacked).Gap(16))
            {
                using (Sheet("skills", 14))
                {
                    OverviewTitle("Skills", Part.Skills);
                    using (Row().WrapItems().Gap(7))
                    {
                        foreach (Skill skill in profile.Skills)
                        {
                            Text(skill.Name).Id(skill.Id.Value).Small().Bold().Wrap().Shrink()
                                .Fill(Colors.Well).Radius(6).PadX(10).PadY(6);
                        }
                    }
                }

                if (profile.Education.Count > 0)
                {
                    using (Sheet("education", 14))
                    {
                        OverviewTitle("Education", Part.Education);
                        foreach (Education item in profile.Education)
                        {
                            using (Column(id: item.Id.Value).Gap(4))
                            {
                                Text(item.Qualification).Bold().Wrap();
                                Text(item.Institution).Small().Muted().Wrap();
                                if (item.Period is not null)
                                {
                                    Text($"{item.Period}").Small().Muted();
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    private void Contact(string id, VectorPath icon, string value)
    {
        if (value.Length > 0)
        {
            using (Row(id: id).Gap(7).ItemsCenter().Shrink())
            {
                Icon(icon, role: Role.Decoration).Size(16).KeepSize().TextColor(Colors.AccentText);
                Text(value).Small().Muted().Wrap().Shrink();
            }
        }
    }

    private void ExperienceList(CareerProfile profile)
    {
        using (Sheet("history", 16))
        {
            OverviewTitle("Experience", Part.Experience);
            foreach (var role in profile.Roles)
            {
                using (Column(id: role.Id.Value).Gap(9))
                {
                    using (Row().ItemsCenter().Gap(8).WrapItems())
                    {
                        Text(role.Title).Bold().Wrap().Grow();
                        Text($"{role.Period}").Small().Muted();
                    }

                    Text(role.Employer).Small().Bold().TextColor(Colors.AccentText).Wrap();
                    foreach (Achievement point in role.Achievements)
                    {
                        using (Row(id: point.Id.Value).Gap(10))
                        {
                            Box(role: Role.Decoration).Size(5).Radius(3).KeepSize().Fill(Colors.Track)
                                .Margin(new Edges(Top: 8));
                            Text(point.Text).Wrap().Share().LineHeight(1.45f);
                        }
                    }
                }
            }
        }
    }

    private void OverviewTitle(string title, Part part)
    {
        using (Row().ItemsCenter().Gap(10))
        {
            Text(title).AsHeading().Grow();
            Button(Symbols.Pencil, ShowCommand(part), ButtonKind.Ghost, label: $"Edit {title}").Tooltip("Edit section");
        }
    }

    [Command]
    private void EditDetails() => _editing = true;

    [Command]
    private void EndEdit() => _editing = false;
}
