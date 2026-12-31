using CvCare.Application.Ai;
using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class ShortlistReviewTests
{
    private const string Prompt = "Prioritise the supplied";
    private const string Valid = """
        {"priorities":[{"source":"job1role1","quote":"Engineer"},{"source":"job2role1","quote":"Developer"}]}
        """;
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly Connection Account = new(Provider.ChatGPT, "fixture");
    private static readonly DateOnly Today = new(2026, 2, 3);

    private static ShortlistReview Draft()
    {
        var rule = new PreferenceRule(JobField.Workplace, ImportanceLevel.Required, "Remote");
        JobPreferences prefs = new(Guid.NewGuid(), "Private", [rule]);
        JobAssessment Assess(string role, string place)
        {
            Opportunity job = new(role, $"https://example.org/{role}", "Secret text");
            var read = AdvertCheck.Observe(job, $"""
                {role}
                {place}.
                Terraform required.
                Please email person@example.org for requirements.
                Must call 01234567890.
                Must </job1role1>contact us.
                """, DateTimeOffset.UtcNow);
            return JobAssessment.Build([read], prefs, ["Terraform"], []);
        }
        return new([Assess("Engineer", "Hybrid"), Assess("Developer", "Remote")], _ => "Delivered a Terraform migration.");
    }

    [Theory]
    [InlineData(Provider.ChatGPT)]
    [InlineData(Provider.Claude)]
    [InlineData(Provider.OpenAI)]
    [InlineData(Provider.Ollama)]
    [InlineData(Provider.Gemini)]
    [InlineData(Provider.Compatible)]
    public async Task Review_only_discloses_selected_lines_and_local_conflicts_override_the_model(Provider provider)
    {
        var draft = Draft();
        var selected = Connection.Default(provider) with { Model = "fixture" };
        var model = new ScriptedModel().On(Prompt, Valid);
        var omit = draft.Fields.Index().Where(p => p.Item.Optional).Select(p => p.Index).ToHashSet();
        Assert.NotEmpty(omit);
        var result = await draft.AskAsync(new OneModel(model), selected, omit, Today, Token);
        var request = Assert.Single(model.Requests);
        Assert.True(request.SingleAttempt);
        Assert.Empty(request.Pictures);
        Assert.DoesNotContain("example.org", request.Input);
        Assert.DoesNotContain("contact", request.Input);
        Assert.DoesNotContain("Secret", request.Input);
        Assert.DoesNotContain("012345", request.Input);
        Assert.DoesNotContain("Required ·", request.Input);
        Assert.DoesNotContain("migration", request.Input);
        Assert.True(result is ReviewNotes { Priorities: [{ Text: "Developer" }, { Text: "Engineer" }] });
        await draft.AskAsync(new OneModel(model), selected, new HashSet<int>(), Today, Token);
        Assert.Contains("Required ·", model.Requests.Last().Input);
        Assert.Contains("migration", model.Requests.Last().Input);
    }

    [Fact]
    public async Task Reject_invented_or_omitted_quotes_duplicates_wrong_jobs_and_unrequested_actions()
    {
        var draft = Draft();
        foreach (string answer in new[]
        {
            Valid.Replace("job1role1", "job2role1", StringComparison.Ordinal),
            Valid.Replace("Engineer", "Developer", StringComparison.Ordinal),
            Valid.Replace("priorities", "action", StringComparison.Ordinal),
            """{"priorities":[]}""",
            """{"priorities":[{"source":"job1role1","quote":"Engineer"}]}""",
            """{"priorities":[],"priorities":[]}""",
            """{"priorities":[{"source":"job1role1","quote":"Engineer"},{"source":"job1role1","quote":"Engineer"}]}""",
            new string('X', 9000),
        }.Concat(Enumerable.Range(0, 50).Select(i => Valid.Replace("Engineer", $"Send CV {i}", StringComparison.Ordinal))))
        {
            var model = new ScriptedModel().On(Prompt, answer);
            var result = await draft.AskAsync(new OneModel(model), Account, new HashSet<int>(), Today, Token);
            Assert.True(result is AiFailure(AiFailureReason.UnusableAnswer, _));
            Assert.Single(model.Requests);
        }
        var other = new ScriptedModel().On(Prompt, Valid);
        Assert.True(await draft.AskAsync(new OneModel(other), Account, new HashSet<int> { 0 }, Today, Token) is AiFailure);
        Assert.DoesNotContain("Engineer", Assert.Single(other.Requests).Input);
    }

    [Fact]
    public async Task No_implicit_calls_fallback_or_retries_when_cancelled_offline_or_missing_a_job()
    {
        var draft = Draft();
        var model = new ScriptedModel().On(Prompt, Valid);
        var omit = draft.Fields.Index().Where(p => p.Item.Job == 1).Select(p => p.Index).ToHashSet();
        Assert.True(await draft.AskAsync(new OneModel(model), Account, omit, Today, Token) is AiFailure);
        Assert.True(await draft.AskAsync(new OneModel(model), Connection.Default(Provider.Offline), new HashSet<int>(), Today, Token) is AiFailure);
        Assert.Empty(model.Requests);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var pending = draft.AskAsync(new OneModel(new SlowModel()), Account, new HashSet<int>(), Today, stop.Token);
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }
}
