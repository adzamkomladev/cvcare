using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Practice;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class PracticeTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static JobApplication Job()
    {
        var now = DateTimeOffset.Now;
        var job = JobApplication.Start(new(Sample.AdvertText), Sample.Brief, Sample.Cv, now)
            .MoveTo(ApplicationStatus.Applied, now);
        return SubmissionRecord.Confirm(job, SentVersion.Checked, TemplateCatalog.BuiltIn[0], now)
            with { Next = new(ReminderKind.Interview, DateOnly.FromDateTime(now.DateTime)), Notes = "private note" };
    }

    [Fact]
    public async Task Practise_from_a_reminder_save_reopen_and_remove_without_changing_the_sent_copy()
    {
        using TemporaryFolder folder = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        ApplicationStore store = new(folder.Data);
        var job = Job();
        await store.SaveAsync(job, Token);
        using (HeadlessHost host = folder.Open(fonts))
        {
            host.Press("Applications", Role.Tab);
            host.Press("Prepare for Platform engineer");
            host.Press("Interview focus", Role.ComboBox);
            host.Press("Technical", Role.Option);
            host.Press("Start offline");
            host.Click("Your answer", Role.TextField);
            host.Type("My practice answer");
            host.Press("Show evidence");
            Assert.Empty(host.Check());
            host.Press("Next question");
            host.Press("Skip");
            host.Press("Skip");
            host.Press("Skip");
            host.Press("Finish practice");
            host.Press("Save practice notes");
            host.WaitFor(() => host.FindAll("Prepare for interview").Count != 0);
        }

        var read = (await store.GetAsync(job.Id, Token))!;
        Assert.Equivalent(job, read with { Practice = null, UpdatedAt = job.UpdatedAt }, strict: true);
        Assert.Equal(PracticeCopy.Sent, read.Practice!.Copy);
        Assert.Equal(InterviewFocus.Technical, read.Practice.Focus);
        Assert.Equal("My practice answer", read.Practice.Notes[0].Answer);
        Assert.True(read.Practice.Notes[1].Skipped);
        using HeadlessHost second = folder.Open(fonts);
        second.Press("Applications", Role.Tab);
        second.Press("Prepare for Platform engineer");
        second.Press("View practice notes");
        second.Press("Remove practice notes");
        second.Press("Remove");
        second.WaitFor(() => second.FindAll("Prepare for interview").Count != 0);
        Assert.Null((await store.GetAsync(job.Id, Token))!.Practice);
    }

    [Fact]
    public async Task A_preview_makes_no_request_and_explicit_review_uses_the_configured_account()
    {
        using TemporaryFolder folder = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        await new ApplicationStore(folder.Data).SaveAsync(Job(), Token);
        var chat = new Connection(Provider.ChatGPT, "gpt-test");
        await new PreferencesStore(folder.Data).SaveAsync(new Preferences { Connection = chat }, Token);
        Capture provider = new();
        using HeadlessHost host = folder.Open(fonts, providers: provider);
        host.Press("Applications", Role.Tab);
        host.Press("Open the CV for Platform engineer");
        host.Press("Progress", Role.Tab);
        host.Press("Prepare for interview");
        host.Press("Start offline");
        host.Click("Your answer", Role.TextField);
        host.Type("I measured deploy time");
        host.Settle();
        host.Press("Review this answer");
        Assert.Null(provider.Chosen);
        host.Press("Send once");
        Assert.Equal(chat, provider.Chosen);
        string input = provider.Sent!.Input;
        Assert.Contains("I measured deploy time", input, StringComparison.Ordinal);
        Assert.DoesNotContain("private note", input, StringComparison.Ordinal);
        Assert.DoesNotContain("Terraform", input, StringComparison.Ordinal);
        Assert.DoesNotContain("Ada Example", input, StringComparison.Ordinal);
        Assert.DoesNotContain("ada@example.com", input, StringComparison.Ordinal);
        Assert.NotEmpty(host.FindAll("AI coaching"));
        Assert.Empty(host.Check());
    }

    [Fact]
    public async Task Declining_discard_preserves_the_answer_and_confirming_it_never_saves()
    {
        using TemporaryFolder folder = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        ApplicationStore store = new(folder.Data);
        var job = Job() with { Sent = new(SentVersion.Unsure, null, DateTimeOffset.Now) };
        await store.SaveAsync(job, Token);
        using HeadlessHost host = folder.Open(fonts);
        host.Press("Applications", Role.Tab);
        host.Press("Prepare for Platform engineer");
        host.Press("Practice CV", Role.ComboBox);
        host.Press("Advert only", Role.Option);
        host.Press("Start offline");
        host.Click("Your answer", Role.TextField);
        host.Type("Only for rehearsal");
        host.Press("Back");
        Assert.Empty(host.Check());
        host.Press("Cancel");
        host.Press("Back");
        host.Press("Discard");
        Assert.NotEmpty(host.FindAll("Prepare for interview"));
        Assert.Null((await store.GetAsync(job.Id, Token))!.Practice);
    }

    private sealed class Capture : IProviders, ILanguageModel
    {
        public ModelRequest? Sent { get; private set; }
        public Connection? Chosen { get; private set; }
        public IChatAccount? Account => null;
        public IApiKeyStore Keys(Connection connection) => new FakeKeys(null);

        public ILanguageModel Connect(Connection connection)
        {
            Chosen = connection;
            return this;
        }

        public Task<ModelReply> AskAsync(ModelRequest request, CancellationToken cancellation)
        {
            Sent = request;
            return Task.FromResult<ModelReply>(new ModelAnswer("""
                {"signal":"specific","followUp":"How did you measure it?","source":"fact1","quote":"deploy time","answerQuote":"measured"}
                """));
        }
    }
}
