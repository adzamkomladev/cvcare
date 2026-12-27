using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Application.Import;
using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Domain.Common;
using CvCare.Domain.Evidence;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class OfflineTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void The_default_is_local_and_never_invents_a_skill()
    {
        Assert.Equal(Provider.Offline, new Preferences().Connection.Provider);
        TailoringResult result = OfflineTailor.Tailor(Sample.Profile, new JobPosting(Sample.AdvertText), Token);
        Assert.True(result is TailoredJob);
        if (result is TailoredJob job)
        {
            Assert.Equal(["Kubernetes", "Go"], job.Cv.Skills.Select(skill => skill.Name));
            Assert.DoesNotContain("Terraform", Editions.Markdown(job.Cv));
            Assert.Contains(job.Cv.Matches, match => match.Coverage == Coverage.None
                && match.Requirement.Importance == Importance.NiceToHave);
            Assert.All(job.Cv.Roles.SelectMany(role => role.Lines), line =>
                Assert.Equal((LineOrigin.Original, Assert.Single(line.Evidence).Text), (line.Origin, line.Text)));
        }
    }

    [Fact]
    public void A_job_title_does_not_count_as_a_met_requirement()
    {
        TailoringResult result = OfflineTailor.Tailor(Sample.Profile,
            new JobPosting("Backend engineer at Acme\nTerraform required"), Token);
        Assert.True(result is TailoredJob { Brief.Company: "Acme", Cv.Matches: [{ Coverage: Coverage.None }] });
    }

    [Fact]
    public void Check_in_excludes_known_tools_and_preserves_technical_punctuation()
    {
        string[] terms = OfflineTailor.MissingSkills(Sample.Profile, "Run Kubernetes with C# and C++ or .NET wanted.");
        Assert.Equal(["C++", ".NET"], terms);
        Assert.False(JobTerms.Contains("JavaScript", "Java"));
        Assert.False(JobTerms.Contains("C++", "C"));
    }

    [Fact]
    public void Custom_sections_are_citable_and_appear_in_every_style()
    {
        CareerProfile profile = Sample.Profile with
        {
            Sections = [new ProfileSection("Languages", [new SectionEntry(new FactId("f1"), "German B2")])],
        };
        Assert.Equal("German B2", FactBook.From(profile)[new FactId("f1")]?.Text);
        TailoredCv cv = OfflineTailor.General(profile);
        Assert.Contains("German B2", Editions.Markdown(cv));
        Assert.Contains("German B2", Editions.Markdown(Editions.Create(cv, PaperStyle.Modern)));
    }

    [Fact]
    public void Hidden_items_and_manual_edits_never_change_the_checked_source()
    {
        CvDocument original = Editions.Create(Sample.Cv, PaperStyle.Classic);
        Paragraph line = original.Sections[0].Items[0].Lines[0];
        Assert.NotNull(line.Source);
        Assert.Null(line.Edit("My words").Source);
        CvDocument edited = original with { Sections = [original.Sections[0] with { Visible = false }] };
        Assert.DoesNotContain(line.Text, Editions.Markdown(edited));
        Assert.Contains(line.Text, Editions.Markdown(original));
    }

    [Fact]
    public void A_resume_prefills_a_reviewable_profile_with_dates_and_sections()
    {
        CareerProfile profile = Prefill.Read("""
            Ada Example
            ada@example.com
            Experience
            Engineer at Acme
            Mar 2021 – Present
            - Built an API
            Skills
            C#, Kubernetes
            Projects
            Community app
            """);
        Assert.Equal("Ada Example", profile.Contact.FullName);
        Assert.Equal("ada@example.com", profile.Contact.Email);
        Assert.Equal(2, profile.Skills.Count);
        Assert.Equal("Built an API", Assert.Single(Assert.Single(profile.Roles).Achievements).Text);
        Assert.Equal("Community app", Assert.Single(Assert.Single(profile.Sections).Entries).Text);
    }

    [Fact]
    public void Markdown_preserves_the_person_and_arbitrary_section_titles()
    {
        CareerProfile profile = Prefill.Read("# ADA EXAMPLE\n**Developer**\nada@example.com · Leeds\n## Community work\n- Tutor");
        Assert.Equal("ADA EXAMPLE", profile.Contact.FullName);
        Assert.Equal("Leeds", profile.Contact.Location);
        Assert.Equal("Developer", profile.Headline);
        Assert.Equal("Community work", Assert.Single(profile.Sections).Title);
    }

    [Fact]
    public async Task A_valid_but_unrelated_fact_cannot_back_a_named_requirement()
    {
        ScriptedModel model = ScriptedModel.Working().On(ScriptedModel.Match,
            """{"matches":[{"requirementId":"q2","coverage":"Strong","factIds":["a1"]}]}""");
        TailoringResult result = await new CvTailor(model).TailorAsync(Sample.Profile, new JobPosting(Sample.AdvertText),
            _ => { }, Token);
        Assert.True(result is TailoredJob job && job.Cv.Matches[1].Coverage == Coverage.None);
    }

    [Theory]
    [InlineData("""{"matches":[null]}""")]
    [InlineData("""{"matches":[],"extra":true}""")]
    [InlineData("""{"matches":[],"matches":[]}""")]
    [InlineData("""{"matches":[{"requirementId":"q1","coverage":2,"factIds":["s2"]}]}""")]
    public async Task Malformed_items_in_model_arrays_fail_closed(string json)
    {
        ScriptedModel model = ScriptedModel.Working().On(ScriptedModel.Match, json);
        TailoringResult result = await new CvTailor(model).TailorAsync(Sample.Profile, new JobPosting(Sample.AdvertText),
            _ => { }, Token);
        Assert.True(result is AiFailure { Reason: AiFailureReason.UnusableAnswer });
    }

    [Fact]
    public async Task A_style_prompt_is_local_by_default_and_cannot_inject_markup()
    {
        DesignResult result = await StyleDesigner.DesignAsync(PaperStyle.Classic, "compact teal right sidebar", null, Token);
        Assert.True(result is PaperStyle { Columns: Columns.Right, Spacing: 2, Accent: "#175652" });
        Assert.False(PaperStyle.Readable("#F0F0F0"));
        Assert.False(PaperStyle.Readable("<script>"));
    }

    [Fact]
    public void Local_style_presets_preserve_the_social_icon_preference()
    {
        PaperStyle current = PaperStyle.Classic with { SocialIcons = true };
        Assert.True(StyleDesigner.Local(current, "modern teal").SocialIcons);
    }
}
