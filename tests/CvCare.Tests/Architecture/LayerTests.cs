using System.Reflection;
using System.Runtime.CompilerServices;
using CvCare.Application.Ai;
using CvCare.Domain.Profiles;
using CvCare.Infrastructure.Storage;

namespace CvCare.Tests.Architecture;

/// <summary>Holds the code to docs/architecture.md.</summary>
public sealed class LayerTests
{
    [Fact]
    public void Domain_depends_on_nothing() => Assert.Empty(OwnReferences(typeof(CareerProfile).Assembly));

    [Fact]
    public void Application_depends_on_the_domain_alone() =>
        Assert.Equal(["CvCare.Domain"], OwnReferences(typeof(ILanguageModel).Assembly));

    [Fact]
    public void Infrastructure_does_not_know_the_desktop() =>
        Assert.DoesNotContain("CvCare", OwnReferences(typeof(DataFolder).Assembly));

    [Fact]
    public void Only_the_composition_knows_which_adapters_are_used()
    {
        string desktop = Path.Combine(Root(), "src", "CvCare.Desktop");
        IEnumerable<string> offenders = Sources(desktop)
            .Where(file => File.ReadAllText(file).Contains("CvCare.Infrastructure", StringComparison.Ordinal))
            .Select(file => Path.GetFileName(file));

        Assert.Equal(["Composition.cs"], offenders);
    }

    [Fact]
    public void Domain_does_no_input_or_output()
    {
        string[] banned = ["System.IO", "System.Net", "File.", "HttpClient", "DateTime.Now", "DateTimeOffset.UtcNow"];

        Assert.DoesNotContain(
            Sources(Path.Combine(Root(), "src", "CvCare.Domain")).Select(File.ReadAllText),
            text => banned.Any(word => text.Contains(word, StringComparison.Ordinal)));
    }

    // CvCare's own assemblies and any package: everything that isn't .NET itself.
    private static IEnumerable<string> OwnReferences(Assembly assembly) => assembly.GetReferencedAssemblies()
        .Select(name => name.Name ?? "")
        .Where(name => !name.StartsWith("System", StringComparison.Ordinal))
        .Order();

    private static IEnumerable<string> Sources(string folder) =>
        Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));

    private static string Root([CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", ".."));
}
