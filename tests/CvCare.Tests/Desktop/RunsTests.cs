using CvCare.Application.Ai;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

/// <summary>Several CVs in hand at once.</summary>
public sealed class RunsTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly string[] Titles = ["First", "Second", "Third", "Fourth"];

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Three_are_made_at_once_the_fourth_waits_and_each_can_be_opened_when_it_is_ready()
    {
        SlowModel model = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = await OpenAsync(model, fonts);
        foreach (string title in Titles)
        {
            Add(host, title);
        }

        host.WaitFor(() => model.Reading == 3);
        host.Settle(work: false);
        Assert.Equal("Waiting for its turn", StatusOf(host, "Fourth"));
        Assert.Empty(host.Check());

        model.Go.SetResult();
        host.WaitFor(() => Titles.All(title => StatusOf(host, title) == "Ready to review"));
        host.Settle();
        Assert.Equal(4, model.Reading);
        host.Click("Open Second", Role.Button);
        host.Settle();
        Assert.NotEmpty(host.FindAll("Save application"));
        Assert.Empty(host.Check());
    }

    [Fact]
    public async Task Stopping_one_leaves_the_others_and_its_advert_can_be_used_again()
    {
        SlowModel model = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = await OpenAsync(model, fonts);
        Add(host, "First");
        Add(host, "Second");
        host.Click("Stop First", Role.Button);
        host.WaitFor(() => StatusOf(host, "First") == "Stopped");
        model.Go.SetResult();
        host.WaitFor(() => StatusOf(host, "Second") == "Ready to review");
        host.Click("Open First", Role.Button);
        host.Settle();
        host.Click("Edit job details", Role.Button);
        host.Settle();
        Assert.Equal(Sample.AdvertText, host.Find("Job advert", Role.TextField).Value);
        Assert.Empty(host.FindAll("Open First"));
    }

    [Fact]
    public async Task Stopping_one_that_waits_to_be_tailored_again_shows_its_own_cv()
    {
        SlowModel model = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = await OpenAsync(model, fonts);
        Add(host, "First");
        model.Go.SetResult();
        host.WaitFor(() => StatusOf(host, "First") == "Ready to review");
        Assert.NotEmpty(ShowOf(host, "First", "Re-tailor CV"));
        host.Click("Back", Role.Button);
        host.Settle();

        model.Go = new(TaskCreationOptions.RunContinuationsAsynchronously);
        foreach (string title in Titles[1..])
        {
            Add(host, title);
        }

        host.WaitFor(() => model.Reading == 4);
        ShowOf(host, "First", "Re-tailor CV");
        host.Click("Re-tailor CV", Role.Button);
        host.Settle(work: false);
        host.Click("Stop", Role.Button);
        host.Settle(work: false);
        Assert.NotEmpty(host.FindAll("Save application"));
        Assert.NotEmpty(host.FindAll("Re-tailor CV"));
        Assert.Equal(4, model.Reading);
    }

    [Fact]
    public async Task What_is_added_to_the_profile_while_a_cv_waits_is_not_sent_with_it()
    {
        const string Later = "Wrote Terraform for the billing API";
        SlowModel model = new();
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = await OpenAsync(model, fonts);
        Add(host, "First");
        model.Go.SetResult();
        host.WaitFor(() => StatusOf(host, "First") == "Ready to review");
        model.Go = new(TaskCreationOptions.RunContinuationsAsynchronously);
        foreach (string title in Titles[1..].Append("Fifth"))
        {
            Add(host, title);
        }

        Assert.Equal("Waiting for its turn", StatusOf(host, "Fifth"));
        ShowOf(host, "First", "Re-tailor CV");
        host.Click(TailoringSteps.AddTo("Terraform is a plus"), Role.Button);
        host.Settle(2, work: false);
        host.Click("Your evidence", Role.TextField);
        host.Type(Later);
        host.Settle(2, work: false);
        host.Click("Save", Role.Button);
        host.WaitFor(() => host.FindAll("Saved to your profile").Count > 0);
        host.Click("Back", Role.Button);
        model.Go.SetResult();
        host.WaitFor(() => StatusOf(host, "Fifth") == "Ready to review");

        Assert.DoesNotContain(model.Asked, request => request.Input.Contains(Later, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Closing_while_one_is_being_made_asks_first()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault();
        using HeadlessHost host = await OpenAsync(new SlowModel(), fonts);
        Add(host, "First");
        host.RequestClose();
        host.Settle(work: false);
        Assert.False(host.QuitRequested);
        Assert.NotEmpty(host.FindAll("Discard and close"));
    }

    private async Task<HeadlessHost> OpenAsync(ILanguageModel model, FontLibrary? fonts)
    {
        await _folder.PrepareAsync(Token);
        HeadlessHost host = _folder.Open(fonts, providers: new OneModel(model));
        // The model stays blocked while we navigate. Its heartbeat can animate indefinitely.
        host.SetSystemPreferences(reducedMotion: true, textScale: 1);
        host.Click("Tailor a CV", Role.Tab);
        host.Settle();
        return host;
    }

    private static List<SemanticNode> ShowOf(HeadlessHost host, string title, string name)
    {
        host.Click($"Open {title}", Role.Button);
        host.Settle(work: false);
        return host.FindAll(name);
    }

    private static string? StatusOf(HeadlessHost host, string title) => host.Find($"Open {title}", Role.Button).Description;

    private static void Add(HeadlessHost host, string title)
    {
        host.Click("Job advert", Role.TextField);
        host.Type(Sample.AdvertText);
        host.Click("Job title", Role.TextField);
        host.Type(title);
        host.Settle(work: false);
        host.Click("Tailor my CV", Role.Button);
        host.Settle(2, work: false);
        host.Click("Back", Role.Button);
        host.Settle(2, work: false);
    }
}
