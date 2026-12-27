using CvCare.Application.Ai;
using CvCare.Application.Import;
using CvCare.Desktop.Look;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Profile;

/// <summary>A profile from a few sentences: described, drafted by a model, checked, and then read over by the
/// user.</summary>
public sealed partial class ProfilePage
{
    private readonly TextEditor _story = new() { Multiline = true };
    private bool _describing;
    private CancellationTokenSource? _drafting;
    private string? _draftProblem;

    private void DraftPanel()
    {
        Connection connection = workspace.Preferences.Connection;
        bool offline = connection.Provider is Provider.Offline || !connection.Valid;
        using (Body("draft"))
        using (Sheet("draft-cv"))
        {
            Heading("Describe your work", "Write it as you'd tell a friend: where you worked and when, what you did there, "
                + "what you're good at and what you studied.");
            TextField(_story, "I'm a backend engineer. I've worked at Globex since March 2021, where I moved 12 services to "
                + "Kubernetes. Before that…", id: "story", label: "About your work").Height(240).PadY(10).Disabled(_drafting is not null);
            if (_story.Value.Length > ProfileDrafter.Limit)
            {
                Text($"Shorten this to {ProfileDrafter.Limit:N0} characters. It has {_story.Value.Length:N0}.").Small()
                    .TextColor(Colors.Error).Wrap();
            }

            if (_draftProblem is { } problem)
            {
                Banner(NoticeKind.Error, problem);
            }

            if (offline)
            {
                using (BannerWithContent(NoticeKind.Info))
                {
                    Text("Drafting needs an AI provider.").Wrap().Grow();
                    Button("Set one up", SetUpCommand);
                }
            }

            using (Row().Gap(12).ItemsCenter().WrapItems())
            {
                Button(Symbols.Sparkle, "Draft my profile", DraftCommand, ButtonKind.Primary).Bold().MinHeight(36)
                    .Disabled(offline || _drafting is not null || string.IsNullOrWhiteSpace(_story.Value)
                        || _story.Value.Length > ProfileDrafter.Limit);
                Button("Cancel", DescribeCommand);
                if (_drafting is not null)
                {
                    Spinner(label: "Drafting your profile");
                }
                else if (!offline)
                {
                    Text($"This text goes to {connection.Provider}. Only what you say in it is kept.").Small().Muted().Wrap().Share();
                }
            }
        }
    }

    [Command]
    private void Describe()
    {
        _drafting?.Cancel();
        _describing = !_describing;
        _draftProblem = null;
    }

    [Command]
    private void SetUp() => configure(Provider.Claude);

    [Command]
    private void Draft()
    {
        if (_edited)
        {
            _replace = WriteDraft;
            return;
        }

        WriteDraft();
    }

    private async void WriteDraft()
    {
        if (_drafting is not null)
        {
            return;
        }

        using CancellationTokenSource drafting = new();
        _drafting = drafting;
        _draftProblem = null;
        try
        {
            ILanguageModel model = providers.Connect(workspace.Preferences.Connection);
            DraftResult result = await ProfileDrafter.DraftAsync(_story.Value, model, drafting.Token);
            if (drafting.IsCancellationRequested)
            {
                return;
            }

            switch (result)
            {
                case ProfileDraft draft:
                    ShowDraft(draft);
                    break;
                case AiFailure failure:
                    _draftProblem = failure.Message;
                    break;
            }
        }
        catch (OperationCanceledException) when (drafting.IsCancellationRequested)
        {
            // The user closed the panel.
        }
        finally
        {
            _drafting = null;
        }
    }

    // How to reach someone isn't asked for, so what the saved profile says about it stays.
    private void ShowDraft(ProfileDraft draft)
    {
        ContactDetails contact = workspace.Profile.Contact;
        CareerProfile profile = draft.Profile with
        {
            Contact = contact.FullName.Length > 0 ? contact : contact with { FullName = draft.Profile.Contact.FullName },
        };
        List<string> notes = ["Read every entry over."];
        if (draft.Undated.Count > 0)
        {
            notes.Add("Add the start and end months that you didn't mention.");
        }

        if (draft.LeftOut > 0)
        {
            notes.Add(draft.LeftOut == 1
                ? "One thing was left out, because your words don't clearly say it."
                : $"{draft.LeftOut} things were left out, because your words don't clearly say them.");
        }

        notes.Add("Saving replaces your profile.");
        Adopt(profile, string.Join(' ', notes));
        foreach (RoleForm role in _form.Roles.Where(role => draft.Undated.Contains(role.Id)))
        {
            role.Period.Start.Value = role.Period.End.Value = "";
        }

        _described = true;
        _describing = false;
        _part = Part.Experience;
    }
}
