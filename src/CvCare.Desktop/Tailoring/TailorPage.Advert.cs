using CvCare.Desktop.Look;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Tailoring;

/// <summary>Review the job text and the destination for the profile before anything goes to a model.</summary>
public sealed partial class TailorPage
{
    private VacancyLink? _source;
    private const int AdvertLimit = 60_000;
    private readonly TextEditor _advert = new() { Multiline = true };
    private readonly TextEditor _title = new();
    private readonly TextEditor _company = new();

    private bool HasAdvert => !string.IsNullOrWhiteSpace(_advert.Value) && _advert.Value.Length <= AdvertLimit;
    private bool HasInput => _pending.Count > 0 || _url.Value.Length + _advert.Value.Length + _title.Value.Length + _company.Value.Length > 0;
    private bool Ready => HasAdvert && _ai.Connection.Valid && _pending.Count == 0;

    private void Start()
    {
        using (Header("Tailor a CV", Below(620) ? "" : "Add as many jobs as you like. Each gets a CV of its own."))
        {
            if (HasInput)
            {
                Button("Clear", AskClearCommand, ButtonKind.Ghost).Disabled(Fetching || _adding);
            }
        }

        using (Body("tailor", gap: 18))
        {
            if (_runs.Count > 0)
            {
                Runs();
            }

            if (!workspace.Profile.HasEvidence)
            {
                using (BannerWithContent(NoticeKind.Info))
                {
                    Text("Save some experience, skills or qualifications before tailoring.").Wrap().Grow();
                    Button("Fill in your profile", FillProfileCommand);
                }
            }

            bool stacked = Below(1050);
            using (Row(id: "setup").Gap(18).FillWidth().ItemsStart().Direction(stacked ? Axis.Column : Axis.Row))
            {
                using (Sheet("advert", 12).Share(stacked ? 0 : 58).FillWidth(stacked))
                {
                    using (Row(id: "job").ItemsCenter())
                    {
                        Text("The job").AsHeading();
                        Spacer();
                        PictureButton();
                    }

                    PictureReview();
                    JobLink();
                    Description();
                    JobDetails();
                    CheckIn();
                }

                using (Sheet("options").Share(stacked ? 0 : 42).FillWidth(stacked))
                {
                    Place(_ai);
                    Rule();
                    LayoutChoice();
                }
            }
        }

        Actions();
        if (_retrieved is not null)
        {
            Confirm("Replace this job description?", "A new advert was read. Keep your current text or replace it.",
                "Replace advert", AcceptAdvertCommand, KeepAdvertCommand);
        }
    }

    private void Description()
    {
        TextField(_advert, "Or paste the job description here", id: "description", label: "Job advert")
            .Height(Below(620) ? 140 : 210).PadY(10).FillWidth().OnChange(AdvertChangedCommand)
            .OnKey(Keys.V, KeyModifiers.Ctrl, PastePictureCommand);
        if (_advert.Value.Length > AdvertLimit)
        {
            Text($"Shorten the advert to {AdvertLimit:N0} characters. It has {_advert.Value.Length:N0}.").Small()
                .TextColor(Colors.Error).Wrap();
        }
    }

    private void JobDetails()
    {
        using (Row(id: "details").Gap(10).FillWidth())
        {
            TextField(_title, "Job title (optional)", label: "Job title").MinHeight(38).Share();
            TextField(_company, "Company (optional)", label: "Company").MinHeight(38).Share();
        }
    }

    private void Actions()
    {
        using (Bar().PadTop(12).WrapItems())
        {
            Button(Symbols.Sparkle, "Tailor my CV", TailorCommand, ButtonKind.Primary).Bold().MinHeight(38)
                .Shortcut(Keys.Enter, KeyModifiers.Ctrl).Disabled(!Ready || !workspace.Profile.HasEvidence || _adding || Fetching);
            Button("Check skills", ScanCommand, ButtonKind.Ghost).Disabled(!HasAdvert || Fetching).MinHeight(38)
                .Tooltip("See which skills in the advert your profile doesn't have");
            using (Row(id: "grounding").Gap(8).ItemsCenter().Grow().MinWidth(240))
            {
                Icon(Symbols.Shield, role: Role.Decoration).Size(16).TextColor(Colors.Success).KeepSize();
                Text($"Every line is checked against your profile. {_ai.Destination}").Small().Muted().Wrap().Share();
            }
        }
    }

    private void Clear()
    {
        _source = null;
        _pending.Clear();
        _url.Value = _advert.Value = _title.Value = _company.Value = "";
        (_template, _retrieved) = (null, null);
        _ai.Use(workspace.Preferences.Connection);
        AdvertChanged();
    }

    /// <summary>Shows the form for another job, with whatever is already typed in it.</summary>
    internal void NewApplication() => _open = null;

    internal bool Import(VacancyLink source, string description)
    {
        if (HasInput || Fetching || _adding || _retrieved is not null)
        {
            return false;
        }

        NewApplication();
        _source = source;
        _url.Value = source.Url;
        _advert.Value = description;
        AdvertChanged();
        return true;
    }

    [Command]
    private void AskClear() => _clearing = true;

    [Command]
    private void ClearForm()
    {
        _clearing = false;
        Clear();
    }

    [Command]
    private void FillProfile() => open(Section.Profile);
}
