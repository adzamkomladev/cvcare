using System.Text.Json;
using CvCare.Application.Import;
using CvCare.Domain.Profiles;
using CvCare.Tests.Support;
using Role = CvCare.Domain.Profiles.Role;

namespace CvCare.Tests.Application;

/// <summary>What a model may take out of someone's description of themselves, and what it must not.</summary>
public sealed class OwnWordsTests
{
    private const string Job = "I work at Globex.\n\n";

    [Theory]
    [InlineData("I have no experience with Rust.")]
    [InlineData("I'd love to learn Rust.")]
    [InlineData("I have no Rust skills.")]
    [InlineData("My colleague knows Rust.")]
    [InlineData("I wanted to learn Rust.")]
    [InlineData("I couldn't get into Rust.")]
    [InlineData("I dont know Rust.")]
    [InlineData("I know Go and Kubernetes—not Rust.")]
    [InlineData("Rust? Never touched it.")]
    [InlineData("Things I've never used:\n- Rust\n- Terraform")]
    [InlineData("Things I've never used:\n\n- Terraform\n- Rust")]
    [InlineData("I want to learn:\n- Rust")]
    [InlineData("I have never used\nRust.")]
    [InlineData("Ich habe Rust nie benutzt.")]
    [InlineData("No he usado Rust.")]
    public async Task What_is_not_known_is_no_skill(string text) => Assert.Empty((await DraftAsync(text, skill: "Rust")).Skills);

    [Theory]
    [InlineData("i work at globex. i know rust. i never used go.")]
    [InlineData("I use Rust. I've never used Go.")]
    [InlineData("Skills:\n- Go\n- Rust")]
    [InlineData("Things I've never used:\n- Go\n\nI know Rust.")]
    [InlineData("Not only do I know Rust, I teach it.")]
    [InlineData("I write Rust for machine learning.")]
    public async Task What_is_known_is_a_skill(string text) =>
        Assert.Equal("rust", Assert.Single((await DraftAsync(text, skill: "Rust")).Skills).Name, ignoreCase: true);

    [Theory]
    [InlineData("I helped migrate 12 services to Kubernetes.", "migrate 12 services to Kubernetes", "Helped migrate 12 services to Kubernetes")]
    [InlineData("I helped my manager with the budget.", "I helped my manager with the budget", "Helped my manager with the budget")]
    [InlineData("I was on the team that built the billing API.", "built the billing API", "I was on the team that built the billing API")]
    [InlineData("I nearly doubled sales.", "doubled sales", "Nearly doubled sales")]
    [InlineData("I cut costs from 50% to 40%.", "I cut costs from 50%", "Cut costs from 50% to 40%")]
    [InlineData("I cut costs by 12% and build times by 40%.", "I cut costs by 12%", "Cut costs by 12%")]
    [InlineData("I've been at Globex since March 2021, where I moved 12 services to Kubernetes.", "moved 12 services to Kubernetes", "Moved 12 services to Kubernetes")]
    [InlineData("I moved the billing API to\nKubernetes at Acme Ltd. Ghana.", "I moved the billing API to Kubernetes at Acme Ltd. Ghana", "Moved the billing API to Kubernetes at Acme Ltd. Ghana")]
    [InlineData("I cut latency from 400–500 ms to 80 ms.", "I cut latency from 400-500 ms to 80 ms", "Cut latency from 400–500 ms to 80 ms")]
    public async Task A_line_is_the_users_words_with_all_that_limits_them(string text, string quote, string line) =>
        Assert.Equal(line, Assert.Single((await RoleAsync(text, achievement: quote)).Achievements).Text);

    [Theory]
    [InlineData("My manager led the migration to Kubernetes.", "led the migration to Kubernetes")]
    [InlineData("My colleague built the billing API.", "built the billing API")]
    [InlineData("I tried to build a billing API.", "build a billing API")]
    [InlineData("I failed to cut costs by 40%.", "cut costs by 40%")]
    [InlineData("I have never used Rust in production.", "used Rust in production")]
    [InlineData("I built an API.", "Built the best API ★★★★★")]
    [InlineData("I cut costs by 40 dollars.", "cut costs by 40%")]
    public async Task What_the_user_did_not_do_is_no_achievement(string text, string quote) =>
        Assert.Empty((await RoleAsync(text, achievement: quote)).Achievements);

    [Theory]
    [InlineData("since March 2021", "Mar 2021 – Present")]
    [InlineData("from March 2018 to May 2020", "Mar 2018 – May 2020")]
    [InlineData("from March 2018 to May 2020 and now I'm at Initech", "Mar 2018 – May 2020")]
    [InlineData("March to June 2023", "Mar 2023 – Jun 2023")]
    [InlineData("March 2021 – June 2023", "Mar 2021 – Jun 2023")]
    [InlineData("from March of 2021 to June of 2023", "Mar 2021 – Jun 2023")]
    [InlineData("March 1, 2021 to June 30, 2023", "Mar 2021 – Jun 2023")]
    [InlineData("Mar '21 to Jun '23", "Mar 2021 – Jun 2023")]
    [InlineData("03/2021 to 06/2023", "Mar 2021 – Jun 2023")]
    [InlineData("Sept. 2021 to date", "Sep 2021 – Present")]
    public async Task Dates_given_to_the_month_are_read(string dates, string expected) =>
        Assert.Equal(expected, (await RoleAsync($"I was there {dates}.", dates: dates)).Period.ToString());

    [Theory]
    [InlineData("until March 2021 and am now freelancing")]
    [InlineData("from March 2018 to May 2020 and at Initech from June 2020 to July 2023")]
    [InlineData("as a junior developer since 2021")]
    [InlineData("in marketing since 2021")]
    [InlineData("from 11/1/2021 to 12/1/2023")]
    [InlineData("from 2018 to 2020")]
    [InlineData("since 2021")]
    [InlineData("since March 2021 when I resigned in June 2023")]
    [InlineData("since March 2021. I left in June 2023")]
    public async Task Dates_that_are_not_clear_are_left_to_the_user(string dates) =>
        Assert.Equal(default, (await RoleAsync($"I was there {dates}.", dates: dates)).Period);

    [Theory]
    [InlineData("I was a designer at Acme. I was an engineer at Globex.", "designer")]
    [InlineData("I was a designer at Acme and an engineer at Globex.", "designer")]
    [InlineData("i was a designer at acme. i was an engineer at globex.", "designer")]
    public async Task A_title_held_elsewhere_is_not_this_jobs(string text, string title) =>
        Assert.Equal("", (await RoleAsync(text, title: title)).Title);

    [Theory]
    [InlineData("I was a designer at Acme and an engineer at Globex.")]
    [InlineData("I'm an engineer. Globex is where I work.")]
    [InlineData("Engineer\nGlobex\nMarch 2021 to June 2023")]
    public async Task A_title_held_there_is(string text) =>
        Assert.Equal("Engineer", (await RoleAsync(text, title: "engineer")).Title);

    [Fact]
    public async Task What_was_done_for_one_employer_never_lands_under_another()
    {
        const string Text = "I worked at Globex from March 2018 to May 2020 and at Initech from June 2020 to July 2023. At Initech I built the billing API.";
        ScriptedModel model = new ScriptedModel().On(ScriptedModel.DraftProfile, """
            {"fullName":"","headline":"","summary":[],"education":[],"skills":[],"roles":[
              {"title":"","employer":"Globex","location":"","dates":"from June 2020 to July 2023","achievements":["I built the billing API"]},
              {"title":"","employer":"Initech","location":"","dates":"from June 2020 to July 2023","achievements":["I built the billing API"]}]}
            """);

        Assert.True(await ProfileDrafter.DraftAsync(Text, model, TestContext.Current.CancellationToken) is ProfileDraft draft
            && draft.Profile.Roles is [{ Achievements: [], Period: var wrong }, { Achievements: [_], Period: { End: not null } }]
            && wrong == default);
    }

    [Fact]
    public async Task Half_a_date_is_not_a_date() =>
        Assert.Equal(default, (await RoleAsync("I was there from 11/2021 to 12/2023.", dates: "1/2021 to 12/2023")).Period);

    [Theory]
    [InlineData("I report to the Head of Engineering at Globex.", "Head of Engineering")]
    [InlineData("I'm assistant to the CEO at Globex.", "CEO")]
    [InlineData("I'm an assistant manager at Globex.", "Manager")]
    [InlineData("I'm deputy head of engineering at Globex.", "Head of engineering")]
    [InlineData("I'm a trainee solicitor at Globex.", "Solicitor")]
    [InlineData("I'm a junior developer at Globex.", "Developer")]
    [InlineData("My boss at Globex is a director.", "Director")]
    [InlineData("I'm the CEO's assistant at Globex.", "CEO")]
    public async Task A_part_of_a_title_is_not_a_title(string text, string title) =>
        Assert.Equal("", (await RoleAsync(text, title: title)).Title);

    [Theory]
    [InlineData("I'm an iOS developer at Globex.", "iOS developer", "iOS developer")]
    [InlineData("I'm a senior nurse at Globex.", "Senior Nurse", "Senior nurse")]
    public async Task A_title_is_kept_as_it_is_written(string text, string title, string expected) =>
        Assert.Equal(expected, (await RoleAsync(text, title: title)).Title);

    [Theory]
    [InlineData("I started a PhD in Physics at Leeds but dropped out.")]
    [InlineData("I failed my PhD in Physics at Leeds.")]
    [InlineData("I left Leeds without a PhD in Physics.")]
    [InlineData("My wife has a PhD in Physics from Leeds.")]
    [InlineData("I did two years of a PhD in Physics at Leeds. I never finished it.")]
    public async Task A_degree_that_was_not_finished_is_left_out(string text) =>
        Assert.Empty((await DraftAsync(text, degree: "PhD in Physics")).Education);

    [Fact]
    public async Task A_degree_is_kept() =>
        Assert.Equal("BSc in Physics", Assert.Single((await DraftAsync("I have a BSc in Physics from Leeds.", degree: "BSc in Physics")).Education).Qualification);

    private static async Task<Role> RoleAsync(string text, string title = "", string dates = "", string achievement = "") =>
        Assert.Single((await DraftAsync(text, title, dates, achievement)).Roles);

    private static async Task<CareerProfile> DraftAsync(
        string text, string title = "", string dates = "", string achievement = "", string skill = "", string degree = "")
    {
        string answer = $$"""
            {"fullName":"","headline":"","summary":[],"roles":[{"title":{{Quoted(title)}},"employer":"Globex","location":"",
              "dates":{{Quoted(dates)}},"achievements":[{{(achievement.Length > 0 ? Quoted(achievement) : "")}}]}],
             "education":[{{(degree.Length > 0 ? $$"""{"qualification":{{Quoted(degree)}},"institution":"","dates":""}""" : "")}}],
             "skills":[{{Quoted(skill)}}]}
            """;
        ScriptedModel model = new ScriptedModel().On(ScriptedModel.DraftProfile, answer);
        DraftResult result = await ProfileDrafter.DraftAsync(Job + text, model, TestContext.Current.CancellationToken);
        return result is ProfileDraft draft ? draft.Profile : CareerProfile.Empty;
    }

    private static string Quoted(string text) => $"\"{JsonEncodedText.Encode(text)}\"";
}
