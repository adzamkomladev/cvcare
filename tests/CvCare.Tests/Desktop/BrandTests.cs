using System.Runtime.CompilerServices;
using System.Text.Json;
using CvCare.Application.Ports;
using CvCare.Desktop.Look;

namespace CvCare.Tests.Desktop;

/// <summary>Holds the look to the brand kit in <c>docs/brand</c>.</summary>
public sealed class BrandTests
{
    [Theory]
    [InlineData("light")]
    [InlineData("dark")]
    public void The_theme_has_the_kits_colours(string mode)
    {
        using JsonDocument tokens = JsonDocument.Parse(File.ReadAllText(TokensFile()));
        JsonElement kit = tokens.RootElement.GetProperty(mode);
        Theme theme = Palette.For(Appearance.System).Resolve(mode == "dark" ? SystemTheme.Dark : SystemTheme.Light);

        Assert.Equal(Named(kit, "canvas"), theme.Background);
        Assert.Equal(Named(kit, "surface"), theme.Surface);
        Assert.Equal(Named(kit, "subtle"), theme.Well);
        Assert.Equal(Named(kit, "text"), theme.Text);
        Assert.Equal(Named(kit, "muted"), theme.MutedText);
        Assert.Equal(Named(kit, "border"), theme.Border);
        Assert.Equal(Named(kit, "input-border"), theme.FieldBorder);
        Assert.Equal(Named(kit, "primary"), theme.Accent);
        Assert.Equal(Named(kit, "on-primary"), theme.OnAccent);
        Assert.Equal(Named(kit, "focus"), theme.FocusRing);
        Assert.Equal(Named(kit, "selection"), theme.Selection);
        Assert.Equal(Named(kit, "positive"), theme.Success);
        Assert.Equal(Named(kit, "warning"), theme.Warning);
        Assert.Equal(Named(kit, "danger"), theme.Error);
    }

    [Fact]
    public void The_typefaces_ship_with_the_app()
    {
        using FontLibrary? fonts = FontLibrary.CreateDefault(Faces.Interface);

        Assert.NotNull(fonts);
        Assert.Contains(fonts.Paths, path => path.EndsWith("Inter.ttf", StringComparison.Ordinal));
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "Manrope-Bold.ttf")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Without_its_typefaces_the_app_uses_the_systems(bool emptyFiles)
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("cvcare-fonts-");
        try
        {
            if (emptyFiles)
            {
                File.WriteAllBytes(Path.Combine(folder.FullName, "Inter.ttf"), []);
                File.WriteAllBytes(Path.Combine(folder.FullName, "Manrope-Bold.ttf"), []);
            }

            using FontLibrary? fonts = FontLibrary.CreateDefault(Faces.InterfaceFrom(folder.FullName));

            Assert.NotNull(fonts);
            Assert.Equal(FontId.Bold, Faces.HeadingFrom(folder.FullName, fonts));
            Assert.DoesNotContain(fonts.Paths, path => path.StartsWith(folder.FullName, StringComparison.Ordinal));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static ColorF Named(JsonElement kit, string name) =>
        ColorF.FromRgb(Convert.ToUInt32(kit.GetProperty(name).GetString()![1..], 16));

    private static string TokensFile([CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "..", "docs", "brand", "cv-care-tokens.json"));
}
