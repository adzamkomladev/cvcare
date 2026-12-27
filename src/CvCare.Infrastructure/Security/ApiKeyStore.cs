using System.ComponentModel;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Security;

/// <summary>The API key, from the environment if it is set there and otherwise from Windows Credential Manager. It is
/// never written to a file.</summary>
public sealed class ApiKeyStore(string? variable = "ANTHROPIC_API_KEY", string credentialName = "CvCare/AnthropicApiKey")
    : IApiKeyStore
{
    public const string Variable = "ANTHROPIC_API_KEY";

    public bool CanSave => OperatingSystem.IsWindows() || SecretService.Available;

    public ApiKeySource Source => FromEnvironment() is not null
        ? ApiKeySource.Environment
        : Saved() is not null ? ApiKeySource.Saved : ApiKeySource.None;

    public string? Read() => FromEnvironment() ?? Saved();

    public void Save(string key)
    {
        if (SecretService.Available)
        {
            SecretService.Write(credentialName, key.Trim());
            return;
        }

        if (!OperatingSystem.IsWindows())
        {
            throw new StorageException("No system credential store is available.");
        }

        try
        {
            WindowsCredentials.Write(credentialName, key.Trim());
        }
        catch (Win32Exception problem)
        {
            throw new StorageException("Windows couldn't save the key.", problem);
        }
    }

    public void Delete()
    {
        if (SecretService.Available)
        {
            SecretService.Delete(credentialName);
            return;
        }

        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            WindowsCredentials.Delete(credentialName);
        }
        catch (Win32Exception problem)
        {
            throw new StorageException("Windows couldn't delete the key.", problem);
        }
    }

    private string? FromEnvironment() => variable is not null &&
        Environment.GetEnvironmentVariable(variable) is { } key && !string.IsNullOrWhiteSpace(key) ? key.Trim() : null;

    private string? Saved()
    {
        if (SecretService.Available)
        {
            return SecretService.Read(credentialName);
        }

        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            return WindowsCredentials.Read(credentialName);
        }
        catch (Win32Exception problem)
        {
            throw new StorageException("Windows couldn't read the saved key.", problem);
        }
    }
}
