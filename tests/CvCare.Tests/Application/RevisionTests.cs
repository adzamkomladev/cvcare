using CvCare.Application.Ai;
using CvCare.Application.Tailoring;
using CvCare.Domain.Common;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class RevisionTests
{
    private const string Example = "Used a little Go to help build the accounts service";
    private const string Advert = "Strong Node.js and Go experience";

    [Fact]
    public void Examples_stay_under_the_selected_role_and_retries_reuse_the_same_fact()
    {
        AdditionalEvidence addition = new(Sample.Initech.Id, Example);
        EvidenceUpdate first = Apply(Sample.Profile, addition, new(Sample.Initech.Id, Example.ToUpperInvariant()));
        EvidenceUpdate again = Apply(first.Profile, addition);
        Assert.Equal(Assert.Single(first.Highlights), Assert.Single(again.Highlights));
        Assert.Same(Sample.Acme, again.Profile.Roles[0]);
        Assert.Equal([Sample.Support.Text, Example], again.Profile.Roles[1].Achievements.Select(a => a.Text));
        Assert.Single(Sample.Initech.Achievements);
        Assert.Equal(Sample.Profile.Skills, again.Profile.Skills);
    }

    [Fact]
    public void Blank_text_or_a_removed_role_cannot_be_saved()
    {
        Assert.True(new AdditionalEvidence(FactId.New(), Example).AddTo(Sample.Profile, Nothing) is EvidenceProblem);
        Assert.True(new AdditionalEvidence(null, " \r\n ").AddTo(Sample.Profile, Nothing) is EvidenceProblem);
    }

    [Fact]
    public void Saving_an_example_again_replaces_it_and_leaves_what_was_there_before()
    {
        AdditionalEvidence first = new(Sample.Acme.Id, $"{Sample.Support.Text}\n{Example}");
        EvidenceUpdate saved = Apply(Sample.Profile with { Roles = [Sample.Acme, Sample.Initech] }, first);
        AdditionalEvidence second = new(Sample.Initech.Id, "Used Go every day");
        EvidenceUpdate moved = second.AddTo(saved.Profile, saved.Added) is EvidenceUpdate update ? update : saved;
        Assert.Equal(Sample.Acme.Achievements, moved.Profile.Roles[0].Achievements);
        Assert.Equal([Sample.Support.Text, "Used Go every day"], moved.Profile.Roles[1].Achievements.Select(a => a.Text));
        Assert.DoesNotContain(moved.Profile.Roles[1].Achievements[0].Id, moved.Added);
        CareerProfile without = AdditionalEvidence.Remove(moved.Profile, moved.Added);
        Assert.Equal(Sample.Initech.Achievements, without.Roles[1].Achievements);
    }

    [Fact]
    public void Taking_back_the_only_additional_experience_takes_its_section_away()
    {
        EvidenceUpdate saved = Apply(Sample.Profile, new AdditionalEvidence(null, Example));
        Assert.Equal(Sample.Profile.Sections, AdditionalEvidence.Remove(saved.Profile, saved.Added).Sections);
    }

    [Fact]
    public void Independent_examples_do_not_get_attributed_to_an_employer()
    {
        EvidenceUpdate update = Apply(CareerProfile.Empty, new AdditionalEvidence(null, "One\r\n Two \n One"));
        Assert.Empty(update.Profile.Roles);
        Assert.Equal(["One", "Two"], Assert.Single(update.Profile.Sections).Entries.Select(entry => entry.Text));
        Assert.Equal(2, update.Highlights.Count);
    }

    [Fact]
    public async Task An_omitted_requirement_can_only_receive_a_partial_match_from_a_relevant_highlight()
    {
        EvidenceUpdate update = Apply(Sample.Profile, new AdditionalEvidence(Sample.Acme.Id, "Trialled Terraform"));
        ScriptedModel model = ScriptedModel.Working().On(ScriptedModel.Match, """{"matches":[]}""");
        TailoringOptions options = new() { Highlights = update.Highlights };
        TailoringResult result = await new CvTailor(model, options).TailorAsync(update.Profile,
            new JobPosting(Sample.AdvertText), _ => { }, TestContext.Current.CancellationToken);
        Assert.True(result is TailoredJob
        {
            Cv.Matches: [
            { Coverage: Coverage.None }, { Coverage: Coverage.Partial, Evidence: [{ Text: "Trialled Terraform" }] }]
        });
    }

    [Fact]
    public async Task A_highlighted_achievement_is_kept_when_the_writer_omits_it()
    {
        EvidenceUpdate update = Apply(Sample.Profile, new AdditionalEvidence(Sample.Acme.Id, Example));
        ScriptedModel model = ScriptedModel.Working().On(ScriptedModel.WriteRole, """
            {"claims":[{"text":"Built a billing API","factIds":["a2"]}]}
            """);
        TailoringOptions options = new() { Highlights = update.Highlights };
        TailoringResult result = await new CvTailor(model, options).TailorAsync(update.Profile,
            new JobPosting(Sample.AdvertText), _ => { }, TestContext.Current.CancellationToken);
        Assert.True(result is TailoredJob { Cv.Roles: [var role, ..] } &&
            role.Lines[0] is { Origin: LineOrigin.Original, Text: Example });
        Assert.All(model.Requests, r => Assert.True(r.AutomaticEffort));
    }

    [Fact]
    public async Task A_little_Go_does_not_satisfy_a_strong_experience_requirement_or_invent_a_skill()
    {
        CareerProfile profile = Sample.Profile with
        {
            Skills = [new Skill(new FactId("node"), "Strong Node.js experience")],
        };
        EvidenceUpdate update = Apply(profile, new AdditionalEvidence(Sample.Acme.Id, Example));
        FactId id = Assert.Single(update.Highlights);
        ScriptedModel model = ScriptedModel.Working().On(ScriptedModel.ReadJob, """
            {"title":"Engineer","company":"","requirements":[{"text":"Strong Node.js and Go experience",
            "quote":"Strong Node.js and Go experience","names":["Node.js","Go"],"importance":"MustHave"}]}
            """).On(ScriptedModel.Match, $$"""
            {"matches":[{"requirementId":"q1","coverage":"Strong","factIds":["node","{{id}}"]}]}
            """).On(ScriptedModel.WriteSummary, $$"""
            {"claims":[{"text":"I have strong Go experience.","factIds":["node","{{id}}"]}]}
            """).On(ScriptedModel.WriteRole, """
            {"claims":[{"text":"Built a billing API","factIds":["a2"]}]}
            """);
        TailoringOptions options = new(Effort.High, Detail.Concise) { Highlights = update.Highlights };
        TailoringResult result = await new CvTailor(model, options).TailorAsync(update.Profile, new JobPosting(Advert),
            _ => { }, TestContext.Current.CancellationToken);
        Assert.True(result is TailoredJob);
        if (result is TailoredJob job)
        {
            RequirementMatch match = Assert.Single(job.Cv.Matches);
            Assert.Equal(Coverage.Partial, match.Coverage);
            Assert.Contains(match.Evidence, citation => citation.Id == id);
            Assert.Equal(Sample.Profile.Summary, Assert.Single(job.Cv.Summary).Text);
            Assert.Equal(Example, job.Cv.Roles[0].Lines[0].Text);
            Assert.DoesNotContain(job.Cv.Roles[1].Lines, line => line.Text == Example);
            Assert.Single(job.Cv.Skills);
        }

        Assert.All(model.Requests, r => Assert.True(r is { Effort: Effort.High, AutomaticEffort: false }));
        Assert.Contains(model.Requests, r =>
            r.Instructions.Contains("one short sentence") && r.Input.Contains(Example));
        Assert.Contains(model.Requests, r => r.Instructions.Contains(ScriptedModel.Match)
            && r.Input.Contains($"<priority_ids>\n[{id}]"));
        Assert.DoesNotContain(model.Requests, r => r.Instructions.Contains(ScriptedModel.WriteRole)
            && r.Input.Contains("Initech") && r.Input.Contains(id.Value));
    }

    private static HashSet<FactId> Nothing => [];

    private static EvidenceUpdate Apply(CareerProfile profile, params AdditionalEvidence[] additions) =>
        additions.Aggregate(new EvidenceUpdate(profile, Nothing, Nothing), (so, addition) =>
            addition.AddTo(so.Profile, Nothing) switch
            {
                EvidenceUpdate update => update,
                EvidenceProblem problem => throw new InvalidOperationException(problem.Message),
            });
}
