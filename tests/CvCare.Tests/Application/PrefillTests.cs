using CvCare.Application.Export;
using CvCare.Application.Import;
using CvCare.Application.Tailoring;
using CvCare.Domain.Common;
using CvCare.Domain.Profiles;
using Role = CvCare.Domain.Profiles.Role;

namespace CvCare.Tests.Application;

public sealed class PrefillTests
{
    [Fact]
    public void Social_links_in_a_header_survive_import_without_turning_profile_ids_into_phone_numbers()
    {
        CareerProfile profile = Prefill.Read("""
            Ada Example
            ada@example.com · github.com/ada linkedin.com/in/ada-123456789 · x.com/ada
            github.com/ada · https://ada.example/work
            """);
        Assert.Equal("github.com/ada · linkedin.com/in/ada-123456789 · x.com/ada · https://ada.example/work",
            profile.Contact.Website);
        Assert.Empty(profile.Contact.Phone);
    }

    [Fact]
    public void A_shared_contact_line_and_consecutive_employers_are_not_merged()
    {
        CareerProfile p = Prefill.Read("""
            Alex Example
            alex@example.com +44 1234 567890
            Work experience
            Developer at Acme | Sep 2023 – Present
            •Maintained
            applications.
            Developer at Example | Mar 2020 – Aug 2023
            •Guided the team.
            """);
        Assert.Equal("+44 1234 567890", p.Contact.Phone);
        Assert.Equal(["Acme", "Example"], p.Roles.Select(r => r.Employer));
        Assert.Equal("Maintained applications.", Assert.Single(p.Roles[0].Achievements).Text);
    }

    [Fact]
    public void Dates_in_the_left_column_start_records_and_wrapped_bullets_stay_together()
    {
        CareerProfile p = Prefill.Read("""
            Alex Example
            9 Example Road, Lagos, Nigeria
            +12345678901 | +23456789012
            Alex Example
            alex@example.org
            alexexample
            Profile
            Background in customer
            support and delivery.
            Work Experience
            2023/01 – Present
            Remote, Ireland
            Support Engineer (Contract)
            Acme
            •Fixed problems with accounts,
            bills and invoices.
            •Trained new starters

            across teams.
            2020/08 – 2022/12
            Remote, Ghana
            QA Engineer
            Example Ltd.
            •Tested changes.
            Education
            2016/09 – 2020/07
            Ghana
            BSc Computing
            Example University
            Skills
            Database Systems
            PostgreSQL, MySQL
            Frontend stacks
            Angular and Vue/Nuxt (Typescript)
            Backend stacks
            Node(Typescript), .NET (C#), and FastAPI (Python)
            Infrastructure
            Docker, Kubernetes,
            Redis, etc.
            """);

        Assert.Equal("9 Example Road, Lagos, Nigeria", p.Contact.Location);
        Assert.Equal("+12345678901 | +23456789012", p.Contact.Phone);
        Assert.Equal("alex@example.org", p.Contact.Email);
        Assert.Empty(p.Headline);
        Assert.Equal("Background in customer support and delivery.", p.Summary);
        Assert.Empty(p.Sections);
        Assert.Equal(2, p.Roles.Count);
        Role first = p.Roles[0];
        Assert.Equal(("Support Engineer (Contract)", "Acme", "Remote, Ireland"),
            (first.Title, first.Employer, first.Location));
        Assert.Equal(Period.TryParse("2023-01", ""), first.Period);
        Assert.Equal(["Fixed problems with accounts, bills and invoices.", "Trained new starters across teams."],
            first.Achievements.Select(a => a.Text));
        Assert.Equal("Example Ltd.", p.Roles[1].Employer);
        Assert.Equal(Period.TryParse("2020-08", "2022-12"), p.Roles[1].Period);
        Assert.Equal("Tested changes.", Assert.Single(p.Roles[1].Achievements).Text);
        Education degree = Assert.Single(p.Education);
        Assert.Equal("BSc Computing", degree.Qualification);
        Assert.Equal("Example University, Ghana", degree.Institution);
        Assert.Equal(Period.TryParse("2016-09", "2020-07"), degree.Period);
        Assert.Equal(["PostgreSQL", "MySQL", "Angular", "Vue/Nuxt (Typescript)", "Node(Typescript)",
            ".NET (C#)", "FastAPI (Python)", "Docker", "Kubernetes", "Redis"], p.Skills.Select(s => s.Name));
    }

    [Fact]
    public void Markdown_export_can_be_imported_with_locations_and_education_dates()
    {
        CareerProfile p = Prefill.Read("""
            Ada Example
            SOFTWARE ENGINEER
            ada@example.org | Leeds | https://example.org
            Professional experience
            Developer at Example
            Feb 2023 - Present · London
            - Delivered changes
            Education
            BSc Physics, Test University
            09/2018 to 06/2021
            """);
        string markdown = Editions.Markdown(OfflineTailor.General(p));
        CareerProfile read = Prefill.Read(markdown);
        Assert.Equal("SOFTWARE ENGINEER", read.Headline);
        Assert.Equal("Leeds", read.Contact.Location);
        Assert.Equal("London", Assert.Single(read.Roles).Location);
        Assert.Equal("Delivered changes", Assert.Single(read.Roles[0].Achievements).Text);
        Education degree = Assert.Single(read.Education);
        Assert.Equal(("BSc Physics", "Test University", Period.TryParse("2018-09", "2021-06")),
            (degree.Qualification, degree.Institution, degree.Period));
    }

    [Theory]
    [InlineData("2023/15 – Present")]
    [InlineData("2023/01 – 2020/06")]
    [InlineData("2021 – 2023")]
    public void Uncertain_dates_do_not_attach_another_job_to_the_previous_employer(string dates)
    {
        CareerProfile p = Prefill.Read($"""
            Ada Example
            Work History
            Engineer at Example | Jan 2024 - Present
            •One thing
            Assistant at Other
            {dates}
            •Another thing
            """);
        Assert.Equal("One thing", Assert.Single(Assert.Single(p.Roles).Achievements).Text);
        Assert.Equal(["Assistant at Other", dates, "Another thing"], Assert.Single(p.Sections).Entries.Select(e => e.Text));
    }

    [Fact]
    public void A_date_first_job_without_location_does_not_borrow_the_first_bullet()
    {
        CareerProfile profile = Prefill.Read("""
            Ada Example
            Employment History
            2022-02 — 2023-12
            Technical Writer
            Acme
            - Wrote guides
            Skills
            Languages: C#, C++, SQL
            Tools: SQL, Git
            """);
        Role role = Assert.Single(profile.Roles);
        Assert.Equal(("Technical Writer", "Acme", ""), (role.Title, role.Employer, role.Location));
        Assert.Equal("Wrote guides", Assert.Single(role.Achievements).Text);
        Assert.Equal(["C#", "C++", "SQL", "Git"], profile.Skills.Select(s => s.Name));
    }
}
