using CvCare.Application.Ai;
using CvCare.Application.Import;
using CvCare.Tests.Support;
using Role = CvCare.Domain.Profiles.Role;

namespace CvCare.Tests.Application;

public sealed class ProfileDrafterTests
{
    private const string Story = """
        I'm Ada Example, a backend engineer. I've worked at Globex since March 2021.
        I moved 12 services to Kubernetes. I helped the team cut costs.
        I have never used Rust, and I want to learn Terraform.
        Before that I was a developer at Initech from 2018 to 2020.
        """;

    [Fact]
    public async Task A_few_sentences_become_a_profile_in_the_users_words()
    {
        ProfileDraft draft = await DraftAsync(ScriptedModel.Working());

        Role role = Assert.Single(draft.Profile.Roles);
        Assert.Equal(("Ada Example", "Backend engineer", "Globex"), (draft.Profile.Contact.FullName, role.Title, role.Employer));
        Assert.Equal("Mar 2021 – Present", role.Period.ToString());
        Assert.Equal("Moved 12 services to Kubernetes", Assert.Single(role.Achievements).Text);
        Assert.Equal((0, 0), (draft.Undated.Count, draft.LeftOut));
    }

    [Fact]
    public async Task What_the_user_never_said_is_left_out_and_counted()
    {
        ProfileDraft draft = await DraftAsync(Answering(
            achievement: "I won an award", skills: "\"Kubernetes\",\"Rust\",\"Terraform\",\"Go\""));

        Assert.Empty(Assert.Single(draft.Profile.Roles).Achievements);
        Assert.Equal("Kubernetes", Assert.Single(draft.Profile.Skills).Name);
        Assert.Equal(4, draft.LeftOut);
    }

    [Fact]
    public async Task An_employer_nobody_mentioned_makes_no_role()
    {
        ScriptedModel model = new ScriptedModel().On(ScriptedModel.DraftProfile, """
            {"fullName":"","headline":"","summary":[],"roles":[{"title":"Astronaut","employer":"NASA","location":"",
              "dates":"","achievements":[]}],"education":[],"skills":[]}
            """);

        DraftResult result = await ProfileDrafter.DraftAsync(Story, model, TestContext.Current.CancellationToken);

        Assert.True(result is AiFailure { Reason: AiFailureReason.NothingFound });
    }

    [Fact]
    public async Task A_provider_that_fails_says_why()
    {
        AiFailure busy = new(AiFailureReason.Busy, "Busy.");
        ScriptedModel model = new ScriptedModel().On(ScriptedModel.DraftProfile, busy);

        DraftResult result = await ProfileDrafter.DraftAsync(Story, model, TestContext.Current.CancellationToken);

        Assert.True(result is AiFailure failure && failure == busy);
    }

    private static async Task<ProfileDraft> DraftAsync(ScriptedModel model) =>
        await ProfileDrafter.DraftAsync(Story, model, TestContext.Current.CancellationToken) switch
        {
            ProfileDraft draft => draft,
            AiFailure failure => throw new InvalidOperationException(failure.Message),
        };

    private static ScriptedModel Answering(string achievement, string skills) =>
        new ScriptedModel().On(ScriptedModel.DraftProfile, $$"""
            {"fullName":"","headline":"","summary":[],
             "roles":[{"title":"backend engineer","employer":"Globex","location":"","dates":"since March 2021",
               "achievements":["{{achievement}}"]}],
             "education":[],"skills":[{{skills}}]}
            """);
}
