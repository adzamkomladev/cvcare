using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Desktop.Look;
using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Tailoring;

/// <summary>The part of the page that fetches an advert, and asks about the skills it names.</summary>
public sealed partial class TailorPage
{
    private readonly TextEditor _url = new();
    private readonly HashSet<string> _selected = [with(StringComparer.OrdinalIgnoreCase)];
    private string[]? _terms;
    private bool _fetching;
    private bool _adding;

    private void JobLink()
    {
        using (Field("Job link", null, "Optional. Fetches a public HTTPS page for you to look over below").FillWidth())
        {
            using (Row().Gap(8).ItemsCenter().FillWidth())
            {
                TextField(_url, "https://", label: "Job link").MinHeight(36).Grow();
                Button("Fetch advert", FetchCommand).Disabled(_fetching || string.IsNullOrWhiteSpace(_url.Value)
                    || _running is not null || _advert.Value.Length > 0);
            }
        }
    }

    private void CheckIn()
    {
        if (_terms is not { } terms)
        {
            return;
        }

        if (terms.Length == 0)
        {
            Banner(NoticeKind.Success, "The advert names no skill that isn't in your profile already.");
            return;
        }

        using (Panel(
            "Which of these do you know?",
            "The advert names them and your profile doesn't. Pick only what you could talk about.",
            Symbols.CheckedSheet))
        {
            using (Row().Gap(12).WrapItems())
            {
                foreach (string term in terms)
                {
                    Checkbox(term, _selected.Contains(term), SelectTermCommand(term), id: term);
                }
            }

            using (Row())
            {
                Button("Add to my profile", AddSkillsCommand).Disabled(_selected.Count == 0 || _adding);
            }
        }
    }

    [Command]
    private void Scan()
    {
        _terms = OfflineTailor.MissingSkills(workspace.Profile, _advert.Value);
        _selected.Clear();
    }

    [Command]
    private void SelectTerm(string term)
    {
        if (!_selected.Add(term))
        {
            _selected.Remove(term);
        }
    }

    [Command]
    private async void AddSkills()
    {
        if (profile.Changed)
        {
            toasts.Show("Save your profile edits first.", NoticeKind.Warning);
            return;
        }

        CareerProfile saved = workspace.Profile;
        Skill[] additions = [.. _selected.Intersect(OfflineTailor.MissingSkills(saved, _advert.Value))
            .Select(name => new Skill(FactId.New(), name))];
        _adding = true;
        try
        {
            await workspace.SaveProfileAsync(saved with { Skills = [.. saved.Skills, .. additions] }, CancellationToken.None);
            if (!profile.Changed)
            {
                profile.ShowSaved();
            }

            Scan();
            toasts.Show("Skills saved to your profile", NoticeKind.Success);
        }
        catch (StorageException error)
        {
            toasts.Show(error.Message, NoticeKind.Error);
        }
        finally
        {
            _adding = false;
        }
    }

    [Command]
    private async void Fetch()
    {
        _fetching = true;
        _error = null;
        switch (await services.Adverts.FetchAsync(_url.Value.Trim(), CancellationToken.None))
        {
            case SourceText source when _advert.Value.Length == 0:
                _advert.Value = source.Text;
                AdvertChanged();
                break;
            case ReadFailure failure:
                _error = failure.Message;
                break;
        }

        _fetching = false;
    }

    [Command]
    private void AdvertChanged()
    {
        _terms = null;
        _job = null;
        _error = null;
    }
}
