using CvCare.Application.Ai;
using CvCare.Application.Tailoring;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Tailoring;

/// <summary>The part of the page that takes the advert, and shows the work on it.</summary>
public sealed partial class TailorPage
{
    private void Start()
    {
        using (Header("Tailor a CV", "Paste a job advert. Your CV is rewritten for it, from your profile alone."))
        {
            if (_job is not null && _running is null)
            {
                Button("Back to your CV", ReviewCommand);
            }
        }

        using (Body("tailor"))
        {
            if (_error is not null)
            {
                Banner(NoticeKind.Error, _error);
            }

            Connection connection = workspace.Preferences.Connection;
            bool stacked = Below(Stacked);
            using (Row(id: "work").Gap(20).ItemsStart().Direction(stacked ? Axis.Column : Axis.Row))
            {
                using (Column().Gap(20).FillWidth(stacked).Share(stacked ? 0 : 3))
                {
                    Advert(connection);
                    CheckIn();
                }

                using (Column().FillWidth(stacked).Share(stacked ? 0 : 2))
                {
                    Steps(connection);
                }
            }
        }
    }

    private void Advert(Connection connection)
    {
        bool offline = connection.Provider is Provider.Offline;
        using (Panel(
            "Job advert",
            offline ? "Paste all of it. Nothing leaves this computer." : Format($"Paste all of it. It goes to {connection.Provider} with your profile's facts."),
            Symbols.Briefcase))
        {
            if (_advert.Value.Length == 0)
            {
                JobLink();
            }

            TextField(_advert, "Paste the advert here", label: "Job advert").Height(280).FillWidth()
                .OnChange(AdvertChangedCommand).Disabled(_running is not null);
            using (Row(id: "go").Bold().Gap(12).ItemsCenter().WrapItems())
            {
                if (_running is null)
                {
                    bool ready = !string.IsNullOrWhiteSpace(_advert.Value) && _advert.Value.Length <= 60_000;
                    Button(Symbols.Sparkle, "Tailor my CV", TailorCommand, ButtonKind.Primary).Bold()
                        .Disabled(!ready || !workspace.Profile.HasEvidence || _adding);
                    Button("Check skills", ScanCommand).Disabled(!ready);
                }
                else
                {
                    Button("Stop", StopCommand);
                }
            }

            if (!workspace.Profile.HasEvidence)
            {
                using (BannerWithContent(NoticeKind.Info))
                {
                    Text("Your profile comes first: save a role with something you did in it, or a skill.").Wrap().Grow();
                    Button("Fill in your profile", FillProfileCommand);
                }
            }
        }
    }

    private void Steps(Connection connection)
    {
        bool offline = connection.Provider is Provider.Offline;
        using (Panel(
            "What happens",
            offline ? "Done in a moment, on this computer." : "Usually a minute or two. You can stop at any time.",
            Symbols.Shield))
        {
            Stage(TailoringStep.ReadingAdvert, "Reading the advert", "What the job asks for, in its own words");
            Stage(TailoringStep.MatchingEvidence, "Finding your evidence", "Which of your facts answer it");
            if (offline)
            {
                Stage(TailoringStep.Writing, "Choosing your lines", "Your own words, the best match first");
            }
            else
            {
                Stage(TailoringStep.Writing, "Writing, and checking every line", "What your facts don't back up is kept out");
            }
        }
    }

    private void Stage(TailoringStep step, string name, string about)
    {
        bool running = _running is not null;
        bool now = running && _step == step;
        bool done = running && _step > step;
        using (Row(id: (int)step).Gap(12).ItemsStart())
        {
            using (Row().Size(24).KeepSize().JustifyCenter().ItemsCenter().Radius(12)
                .Fill(done ? Colors.Tint(Colors.Success) : Colors.Well))
            {
                if (now)
                {
                    Spinner(label: name).Size(14);
                }
                else if (done)
                {
                    Icon(Icons.Check, role: Role.Decoration).Size(14).TextColor(Colors.Success);
                }
                else
                {
                    Text($"{(int)step + 1}").Caption().Bold().Muted();
                }
            }

            using (Column().Grow().Gap(1))
            {
                Text(name).Bold(now).Wrap();
                Text(about).Small().Muted().Wrap();
            }
        }
    }

    [Command]
    private void FillProfile() => open(Section.Profile);
}
