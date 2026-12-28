using CvCare.Application.Ports;
using CvCare.Desktop.Look;

namespace CvCare.Desktop;

/// <summary>The window's own title bar, and the search in it that goes anywhere.</summary>
public sealed partial class CvCareApp
{
    private const float BarHeight = 56;
    private const float LogoHeight = 30;
    private const float ToolHeight = 34;
    private static readonly KeyChord FindKeys = new(Keys.K, KeyModifiers.Ctrl);

    /// <summary>The window as it opens: filling the screen, with the size it goes back to when it is restored,
    /// which fits a small laptop: a taller one would have its title bar above the top of the screen.</summary>
    internal static WindowOptions Opening { get; } = new()
    {
        Title = Brand.Name,
        Width = 1160,
        Height = 680,
        MinWidth = 420,
        MinHeight = 480,
        State = WindowState.Maximized,
        Frame = WindowFrame.Custom,
    };

    private readonly PaletteState _palette = new();
    private PaletteCommand<Command>[] _finds = [];

    private void TopBar(bool narrow)
    {
        bool custom = Window.Frame is not WindowFrame.System;
        using ((custom ? TitleBar(id: "bar") : Row(id: "bar")).FillWidth().Height(BarHeight).ItemsCenter())
        {
            WindowButtons(TitleBarSide.Start);
            using (Row().Width(narrow ? null : RailWidth).Share(narrow).Height(BarHeight).ItemsCenter()
                .PadStart(narrow ? 20 : 24).Fill(narrow ? Colors.Surface : Rail))
            {
                Image(Brand.Logo(Colors.IsDark), label: Brand.Name).Size(LogoHeight * Brand.LogoShape, LogoHeight);
            }

            Search(narrow);
            using (Row().Share().Height(BarHeight).Gap(8).JustifyEnd().ItemsCenter().PadEnd(custom ? 0 : 14))
            {
                if (!Below(960) && _loaded)
                {
                    ProviderLink();
                }

                ThemeButton();
                WindowButtons();
            }
        }
    }

    private void Search(bool narrow)
    {
        if (narrow)
        {
            Tool(Icons.Search, "Search", FindCommand);
            return;
        }

        using (Row(id: "find", role: Role.Button, label: "Search").OnClick(FindCommand).Width(300).Height(ToolHeight)
            .Margin(new Edges(Start: 24)).Gap(10).ItemsCenter()
            .PadStart(12).PadEnd(8).Radius(Colors.Radius).Fill(Colors.Background).HoverFill(Colors.Well))
        {
            Icon(Icons.Search, role: Role.Decoration).Size(15).Muted();
            Text("Search workspace").Small().Muted().Grow();
            ShortcutKeys(FindKeys, role: Role.Decoration);
        }
    }

    private void ThemeButton()
    {
        (VectorPath icon, string name, Appearance other) = Colors.IsDark
            ? (Symbols.Sun, "Light theme", Appearance.Light)
            : (Symbols.Moon, "Dark theme", Appearance.Dark);
        Tool(icon, name, WearCommand(other));
    }

    // An icon that stands alone needs more size than one beside its words, and the height of the search next to it.
    private void Tool(VectorPath icon, string name, Command command)
    {
        using (Row(id: name, role: Role.Button, label: name).OnClick(command).Size(ToolHeight).Center().Radius(Colors.Radius)
            .HoverFill(Colors.Well).Tooltip(name))
        {
            Icon(icon, role: Role.Decoration).Size(19).Muted();
        }
    }

    private static VectorPath IconOf(Appearance appearance) => appearance switch
    {
        Appearance.Light => Symbols.Sun,
        Appearance.Dark => Symbols.Moon,
        _ => Symbols.Sliders,
    };

    [Command]
    private async void Wear(Appearance appearance)
    {
        try
        {
            await _workspace.UpdateAsync(p => p with { Appearance = appearance }, CancellationToken.None);
            Theme = Palette.For(appearance);
        }
        catch (StorageException problem)
        {
            _toasts.Show(problem.Message, NoticeKind.Error);
        }
    }

    [Command]
    private void Find()
    {
        _finds =
        [
            .. Enum.GetValues<Section>().Select(section =>
                new PaletteCommand<Command>(NameOf(section), OpenCommand(section), "Go to", Icon: IconOf(section))),
            .. _workspace.HistoryLoading ? new[] { new PaletteCommand<Command>(
                "Opening saved applications", OpenCommand(Section.Applications), "Applications") } : [],
            .. _workspace.Applications.Select(job => new PaletteCommand<Command>(
                job.Title, OpenJobCommand(job), job.Company, Icon: Symbols.Briefcase, Keywords: "application job")),
            .. Enum.GetValues<Appearance>().Select(appearance => new PaletteCommand<Command>(
                $"{appearance} theme", WearCommand(appearance), "Theme", Icon: IconOf(appearance), Keywords: "appearance colour mode")),
        ];
        _palette.Open();
    }

    [Command]
    private void Close() => _palette.Close();

    [Command]
    private void OpenJob(ApplicationSummary job)
    {
        Go(Section.Applications);
        _applications.Visit(job);
    }
}
