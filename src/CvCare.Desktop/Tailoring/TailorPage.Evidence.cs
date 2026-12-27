using CvCare.Application.Ports;
using CvCare.Application.Tailoring;
using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Tailoring;

/// <summary>What the review asks for: each piece of evidence saved by itself, and one run with all of it.</summary>
public sealed partial class TailorPage
{
    // What was put in the profile here since its CV was last tailored, and so can still be taken out again.
    private readonly HashSet<FactId> _added = [];

    /// <summary>Tailors the CV again with everything added since.</summary>
    internal void Again(TailorRun run) => Make(run);

    /// <summary>Starts writing evidence for a requirement.</summary>
    internal void Add(TailorRun run, string requirement) =>
        run.Drafts.TryAdd(requirement, new EvidenceDraft(workspace.Profile));

    /// <summary>Lets go of words that were never saved.</summary>
    internal void Discard(TailorRun run, string requirement) => run.Drafts.Remove(requirement);

    /// <summary>Saves the user's words to their profile. The CV stays as it is until it is tailored again.</summary>
    internal async void Save(EvidenceDraft draft)
    {
        if (!draft.Ready || !CanStore(draft))
        {
            return;
        }

        (int place, string text) = (draft.Place.Selected, draft.Text.Value);
        switch (draft.AddTo(workspace.Profile, Removable(draft)))
        {
            case EvidenceProblem problem:
                draft.Problem = problem.Message;
                break;
            case EvidenceUpdate update:
                if (await StoreAsync(draft, update.Profile))
                {
                    _added.UnionWith(update.Added);
                    draft.Keep(update, place, text);
                }

                break;
        }
    }

    /// <summary>Takes what was saved out of the profile again.</summary>
    internal async void TakeBack(TailorRun run, string requirement)
    {
        if (run.Drafts.TryGetValue(requirement, out EvidenceDraft? draft) && !draft.Storing && CanStore(draft)
            && await StoreAsync(draft, AdditionalEvidence.Remove(workspace.Profile, Removable(draft))))
        {
            run.Drafts.Remove(requirement);
        }
    }

    // Two requirements can rest on the same line. It goes when the last of them lets go of it.
    private HashSet<FactId> Removable(EvidenceDraft draft)
    {
        HashSet<FactId> facts = [.. draft.Saved?.Highlights ?? (IEnumerable<FactId>)[]];
        facts.IntersectWith(_added);
        facts.ExceptWith(_runs.SelectMany(run => run.Drafts.Values).Where(other => other != draft)
            .SelectMany(other => other.Saved?.Highlights ?? (IEnumerable<FactId>)[]));
        return facts;
    }

    // The profile is saved whole, so what is being typed there would be lost or saved unasked.
    private bool CanStore(EvidenceDraft draft)
    {
        draft.Problem = profile.Edited || profile.Busy ? "Finish and save your profile edits first. Your words are still here." : null;
        return draft.Problem is null;
    }

    private async Task<bool> StoreAsync(EvidenceDraft draft, CareerProfile updated)
    {
        draft.Storing = true;
        try
        {
            await profile.SaveEvidenceAsync(updated, CancellationToken.None);
            return true;
        }
        catch (StorageException problem)
        {
            draft.Problem = problem.Message;
            return false;
        }
        finally
        {
            draft.Storing = false;
        }
    }
}
