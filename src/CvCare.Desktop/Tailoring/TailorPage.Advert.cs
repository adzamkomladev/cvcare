using CvCare.Application.Ai;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Tailoring;

/// <summary>The part of the page that takes the advert.</summary>
public sealed partial class TailorPage
{
    private void Start()
    {
        using (Header("Tailor a CV", "Paste a job advert. Your CV is rewritten for it, and every line is checked against your profile."))
        {
            if (_job is not null && _running is null)
            {
                Button("Back to your CV", ReviewCommand);
            }
        }

        using (Body("tailor"))
        {
            if (_running is not null)
            {
                Working();
                return;
            }

            using (Column(id: "advert").Gap(18).FillWidth().MaxWidth(PageWidth))
            {
                if (_error is not null)
                {
                    Banner(NoticeKind.Error, _error);
                }

                Advert(workspace.Preferences.Connection.Provider);
                CheckIn();
            }
        }
    }

    private void Advert(Provider provider)
    {
        if (!workspace.Profile.HasEvidence)
        {
            using (BannerWithContent(NoticeKind.Info))
            {
                Text("Your profile comes first: save a role with something you did in it, or a skill.").Wrap().Grow();
                Button("Fill in your profile", FillProfileCommand);
            }
        }

        TextField(_advert, "Paste the advert here", label: "Job advert").Height(300).PadY(10).FillWidth().OnChange(AdvertChangedCommand);
        if (_advert.Value.Length == 0)
        {
            JobLink();
        }

        using (Row(id: "go").Gap(12).ItemsCenter().WrapItems())
        {
            bool ready = !string.IsNullOrWhiteSpace(_advert.Value) && _advert.Value.Length <= 60_000;
            Button(Symbols.Sparkle, "Tailor my CV", TailorCommand, ButtonKind.Primary).Bold().Shortcut(Keys.Enter, KeyModifiers.Ctrl)
                .Disabled(!ready || !workspace.Profile.HasEvidence || _adding);
            Button("Check skills", ScanCommand).Disabled(!ready);
            Text(provider is Provider.Offline
                ? "Nothing leaves this computer."
                : Format($"The advert and your profile's facts go to {provider}.")).Small().Muted().Wrap();
        }
    }

    [Command]
    private void FillProfile() => open(Section.Profile);
}
