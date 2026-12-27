using CvCare.Application.Ai;
using CvCare.Application.Tailoring;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Tailoring;

/// <summary>Review the job text and the destination for the profile before anything goes to a model.</summary>
public sealed partial class TailorPage
{
    private const int AdvertLimit = 60_000;
    private readonly TextEditor _title = new();
    private readonly TextEditor _company = new();

    private bool HasAdvert => !string.IsNullOrWhiteSpace(_advert.Value) && _advert.Value.Length <= AdvertLimit;
    private bool Ready => HasAdvert && _revision.Connection.Valid;

    private void Start()
    {
        using (Header("Tailor a CV", Below(620) ? "" : "Start with a vacancy link or paste the job description."))
        {
            if (_job is not null && _running is null)
            {
                Button("Back to your CV", ReviewCommand);
            }

            if (HasInput && _running is null)
            {
                Button("New application", NewApplicationCommand).Disabled(Fetching || _adding || _saving);
            }
        }

        using (Body("tailor", gap: 18))
        {
            if (_running is not null)
            {
                Working();
                return;
            }

            if (_error is not null)
            {
                Banner(NoticeKind.Error, _error);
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
                using (Sheet("advert").Share(stacked ? 0 : 55).FillWidth(stacked))
                {
                    Heading(Symbols.Briefcase, "Job details");
                    JobLink();
                    Description();
                    JobDetails();
                    CheckIn();
                }

                using (Sheet("options", 14).Share(stacked ? 0 : 45).FillWidth(stacked))
                {
                    ProviderChoice();
                    Rule();
                    LayoutChoice();
                }
            }

            if (Below(Stacked))
            {
                Grounding();
            }
        }

        Actions();
        if (_retrieved is not null)
        {
            Confirm("Replace this job description?", "The link returned a new advert. Keep your current text or replace it.",
                "Replace advert", AcceptAdvertCommand, KeepAdvertCommand);
        }
    }

    private void Description()
    {
        using (Column().Gap(7))
        {
            using (Row().ItemsCenter().Gap(10))
            {
                Text("Job description").Bold().Grow();
                if (_advert.Value.Length > 0)
                {
                    Text($"{_advert.Value.Length:N0} / 60,000").Small().Muted();
                }
            }

            TextField(_advert, "Paste the job description here", id: "description", label: "Job advert")
                .Height(Below(620) ? 132 : 172).PadY(10).FillWidth().OnChange(AdvertChangedCommand);
            Text(_advert.Value.Length > AdvertLimit ? "Shorten the advert to 60,000 characters or fewer."
                : "If the site needs a login or blocks fetching, paste the text here.").Small().Muted().Wrap();
        }
    }

    private void JobDetails()
    {
        using (Column().Gap(6))
        {
            Text("Title and company").Bold();
            using (Row().Gap(10).FillWidth())
            {
                TextField(_title, "Job title", label: "Job title").MinHeight(36).Share().OnChange(DetailsCommand);
                TextField(_company, "Company", label: "Company").MinHeight(36).Share().OnChange(DetailsCommand);
            }

            Text("Optional. Leave blank to use the details from the advert.").Small().Muted().Wrap();
        }
    }

    private void Grounding()
    {
        bool stacked = Below(Stacked);
        using (Row(id: "grounding").Gap(10).Pad(10).Radius(Colors.CardRadius).Fill(Colors.Well)
            .ItemsCenter().Share(!stacked).FillWidth(stacked))
        {
            Icon(Symbols.Shield, role: Role.Decoration).Size(18).TextColor(Colors.Success).KeepSize();
            using (Column().Share().Gap(2))
            {
                Text("We check every rewrite against your profile and flag gaps.").Small().Bold().Wrap();
                if (!stacked)
                {
                    Destination();
                }
            }
        }
    }

    private void Destination() => Text(_revision.Provider == Provider.Offline ? "Tailoring stays on this device."
        : Format($"The advert and your profile facts go to {_revision.Provider}.")).Small().Muted().Wrap();

    private void Actions()
    {
        using (Bar().PadTop(12).WrapItems())
        {
            Button(Symbols.Sparkle, "Tailor my CV", TailorCommand, ButtonKind.Primary).Bold().MinHeight(38)
                .Shortcut(Keys.Enter, KeyModifiers.Ctrl).Disabled(!Ready || !workspace.Profile.HasEvidence || _adding || Fetching);
            Button("Check skills", ScanCommand).Disabled(!HasAdvert || Fetching).MinHeight(38);
            if (Below(Stacked))
            {
                Destination();
            }
            else
            {
                Grounding();
            }
        }
    }

    private TailoredJob WithDetails(TailoredJob job) => job with
    {
        Brief = job.Brief with
        {
            Title = string.IsNullOrWhiteSpace(_title.Value) ? job.Brief.Title : _title.Value.Trim(),
            Company = string.IsNullOrWhiteSpace(_company.Value) ? job.Brief.Company : _company.Value.Trim(),
        },
    };

    [Command]
    private void Details()
    {
        _job = null;
        _saved = null;
    }

    [Command]
    private void FillProfile() => open(Section.Profile);
}
