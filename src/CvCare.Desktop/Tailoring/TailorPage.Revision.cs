using CvCare.Application.Export;
using CvCare.Application.Tailoring;
using CvCare.Domain.Applications;

namespace CvCare.Desktop.Tailoring;

/// <summary>Revisiting a saved CV starts a separate draft. The original and any manual edits remain intact.</summary>
public sealed partial class TailorPage
{
    private bool _discarding;
    private bool _starting;

    private bool HasInput => _url.Value.Length + _advert.Value.Length + _title.Value.Length + _company.Value.Length > 0;

    public bool Changed => _revision.Changed;

    [Command]
    internal void NewApplication()
    {
        if (_running is not null || _adding || _saving || Fetching)
        {
            toasts.Show("Finish the current operation first.", NoticeKind.Warning);
            return;
        }

        _starting = Changed || (_saved is null && HasInput);
        if (!_starting)
        {
            ClearApplication();
        }
    }

    [Command]
    private void ClearApplication()
    {
        _starting = _discarding = _reviewing = false;
        _url.Value = _advert.Value = _title.Value = _company.Value = "";
        _template = null;
        _retrieved = null;
        AdvertChanged();
        Connected(workspace.Preferences.Connection);
    }

    public bool Resume(JobApplication application, string? requirement)
    {
        if (_running is not null || _adding || _saving || Fetching || Changed)
        {
            toasts.Show("Finish your current changes in Tailor a CV first.", NoticeKind.Warning);
            return false;
        }

        _advert.Value = application.Posting.Text;
        _url.Value = "";
        _title.Value = application.Brief.Title;
        _company.Value = application.Brief.Company;
        _linkError = null;
        AdvertChanged();
        _template = application.Layout ?? TemplateCatalog.Default(workspace.Preferences);
        Show(application.Posting, new TailoredJob(application.Brief, application.Cv));
        _saved = application;
        if (requirement is not null)
        {
            _revision.Add(requirement);
        }

        return true;
    }

    private async Task<bool> SaveEvidenceAsync(CancellationToken cancellation)
    {
        if (_revision.Drafts.Count == 0)
        {
            return true;
        }

        if (profile.Changed || profile.Busy)
        {
            _error = "Finish and save your profile edits first. Your examples are still here.";
            return false;
        }

        var additions = _revision.Drafts.Values.Select(draft => draft.Read());
        switch (AdditionalEvidence.Apply(workspace.Profile, additions))
        {
            case EvidenceProblem problem:
                _error = problem.Message;
                return false;
            case EvidenceUpdate update:
                await profile.SaveEvidenceAsync(update.Profile, cancellation);
                _revision.Highlights.UnionWith(update.Highlights);
                _revision.Drafts.Clear();
                toasts.Show("Evidence saved to your profile", NoticeKind.Success);
                return true;
            default:
                return false;
        }
    }

    [Command]
    private void Leave()
    {
        _discarding = Changed;
        if (!_discarding)
        {
            Discard();
        }
    }

    [Command]
    private void Discard()
    {
        _revision.Drafts.Clear();
        _discarding = _reviewing = false;
    }

    [Command]
    private void Stay() => _discarding = _starting = false;
}
