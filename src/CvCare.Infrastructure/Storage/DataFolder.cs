namespace CvCare.Infrastructure.Storage;

/// <summary>Where CvCare keeps its files.</summary>
public sealed class DataFolder(string path, DocumentCipher? cipher = null)
{
    public string Path { get; } = path;
    public DocumentCipher? Cipher { get; } = cipher;
    public LocalDocuments Documents { get; } = new(cipher);

    /// <summary>Set this to keep the data elsewhere: a synced folder, or a throwaway one for a scripted run.</summary>
    public const string Variable = "CVCARE_DATA";

    public string ProfileFile => System.IO.Path.Combine(Path, "profile.json");

    public string ApplicationsFolder => System.IO.Path.Combine(Path, "applications");

    public static DataFolder Resolve() =>
        Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } chosen
            ? new DataFolder(System.IO.Path.GetFullPath(chosen))
            : new DataFolder(System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CvCare"));
}
