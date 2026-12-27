using System.ComponentModel;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Security;

/// <summary>The API key, from the environment if it is set there and otherwise from Windows Credential Manager. It is
/// never written to a file.</summary>
public sealed class ApiKeyStore : IApiKeyStore
{
    public const string Variable = "ANTHROPIC_API_KEY";

    private const string CredentialName = "CvCare/AnthropicApiKey";

    public bool CanSave => OperatingSystem.IsWindows();

    public ApiKeySource Source => FromEnvironment() is not null
        ? ApiKeySource.Environment
        : Saved() is not null ? ApiKeySource.Saved : ApiKeySource.None;

    public string? Read() => FromEnvironment() ?? Saved();

    public void Save(string key)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new StorageException($"This system has no credential store CvCare can use. Set {Variable} instead.");
        }

        try
        {
            WindowsCredentials.Write(CredentialName, key.Trim());
        }
        catch (Win32Exception problem)
        {
            throw new StorageException("Windows couldn't save the key.", problem);
        }
    }

    public void Delete()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            WindowsCredentials.Delete(CredentialName);
        }
        catch (Win32Exception problem)
        {
            throw new StorageException("Windows couldn't delete the key.", problem);
        }
    }

    private static string? FromEnvironment() =>
        Environment.GetEnvironmentVariable(Variable) is { } key && !string.IsNullOrWhiteSpace(key) ? key.Trim() : null;

    private static string? Saved()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            return WindowsCredentials.Read(CredentialName);
        }
        catch (Win32Exception problem)
        {
            throw new StorageException("Windows couldn't read the saved key.", problem);
        }
    }
}
