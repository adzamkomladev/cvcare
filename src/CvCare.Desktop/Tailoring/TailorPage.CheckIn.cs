using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Tailoring;

/// <summary>The local check for skills named in the advert.</summary>
public sealed partial class TailorPage
{
    private readonly HashSet<string> _selected = [with(StringComparer.OrdinalIgnoreCase)];
    private string[]? _terms;
    private bool _adding;

    private void CheckIn()
    {
        if (_terms is not { } terms)
        {
            return;
        }

        if (terms.Length == 0)
        {
            Banner(NoticeKind.Success, "All recognised skills are already in your profile.").Id("skills");
            return;
        }

        using (Column(id: "skills").Gap(14).Pad(20).Radius(Colors.CardRadius).Fill(Colors.Well))
        {
            Text("Which of these do you know?").Lead().Bold();
            Text("The advert names them and your profile doesn't. Pick only what you could talk about.").Muted().Wrap();
            using (Row().Gap(12).WrapItems())
            {
                foreach (string term in terms)
                {
                    Checkbox(term, _selected.Contains(term), SelectTermCommand(term), id: term);
                }
            }

            Button("Add to my profile", AddSkillsCommand).AlignSelf(Align.Start).Disabled(_selected.Count == 0 || _adding);
        }
    }

    [Command]
    private void Scan()
    {
        _terms = OfflineTailor.MissingSkills(workspace.Profile, _advert.Value);
        _selected.Clear();
        ScrollIntoView("skills");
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
        if (profile.Changed || profile.Busy)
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
            await profile.SaveEvidenceAsync(saved with { Skills = [.. saved.Skills, .. additions] }, CancellationToken.None);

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
    private void AdvertChanged()
    {
        _revision.Clear();
        _terms = null;
        _job = null;
        _saved = null;
        _posting = null;
        _error = null;
        _linkError = null;
    }
}
