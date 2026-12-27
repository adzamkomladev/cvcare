using CvCare.Application.Ports;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

public sealed class VacancyImportTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Changing_the_link_cancels_the_fetch_and_ignores_a_late_response()
    {
        await new ProfileStore(_folder.Data).SaveAsync(Sample.Profile, Token);
        Delayed reader = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, adverts: reader);
        Fetch(host);
        host.Click("Job vacancy URL", Role.TextField);
        host.Type("1");
        host.WaitFor(() => reader.FetchToken.IsCancellationRequested);
        Assert.True(reader.FetchToken.IsCancellationRequested);
        reader.Reply.SetResult(new SourceText("Should never appear in the advert"));
        host.WaitFor(() => host.FindAll("Fetch advert").Count > 0);
        host.Click("Job advert", Role.TextField);
        host.Type(Sample.AdvertText);
        host.Settle();
        host.Click("Tailor my CV", Role.Button);
        host.WaitFor(() => host.FindAll("Save application").Count > 0);
        host.Settle();
        host.Click("Save application", Role.Button);
        host.WaitFor(() => host.FindAll("Edit and export").Count > 0);
        var saved = Assert.Single((await new ApplicationStore(_folder.Data).ListAsync(Token)).Applications);
        Assert.Equal(Sample.AdvertText, saved.Posting.Text);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(60_001)]
    public void An_empty_or_oversized_response_prompts_for_a_paste(int length)
    {
        Delayed reader = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts, adverts: reader);
        Fetch(host);
        reader.Reply.SetResult(new SourceText(new string('a', length)));
        host.WaitFor(() => host.FindAll("Couldn't extract a usable advert. Paste the job description below.").Count > 0);
        Assert.NotEmpty(host.FindAll("Job advert"));
    }

    [Fact]
    public async Task Previewing_a_sample_never_puts_sample_facts_into_an_empty_profile()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = _folder.Open(fonts);
        host.Click("Templates", Role.Tab);
        host.Settle();
        Assert.NotEmpty(host.FindAll("Sample CV"));
        host.Click("Portfolio", Role.Button);
        host.Settle();
        host.Click("Use for tailoring", Role.Button);
        host.Settle();
        Assert.NotEmpty(host.FindAll("Fill in your profile"));
        Assert.False((await new ProfileStore(_folder.Data).LoadAsync(Token)).HasEvidence);
    }

    private static void Fetch(HeadlessHost host)
    {
        host.Click("Tailor a CV", Role.Tab);
        host.Settle();
        host.Click("Job vacancy URL", Role.TextField);
        host.Type("https://example.org/careers/4");
        host.Settle();
        host.Click("Fetch advert", Role.Button);
        host.WaitFor(() => host.FindAll("Cancel").Count > 0);
    }

    private sealed class Delayed : IAdvertReader
    {
        public TaskCompletionSource<ReadResult> Reply { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken FetchToken { get; private set; }

        public Task<ReadResult> FetchAsync(string address, CancellationToken cancellation)
        {
            FetchToken = cancellation;
            return Reply.Task;
        }
    }
}
