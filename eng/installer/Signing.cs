using static Tool;

// Identities are public certificate selectors. Private keys stay in the runner's certificate store or keychain.
internal static class Signing
{
    private static string Certificate => Environment.GetEnvironmentVariable("CVCARE_WINDOWS_CERT") ?? "";
    private static string Identity => Environment.GetEnvironmentVariable("CVCARE_MAC_IDENTITY") ?? "";
    private static string Profile => Environment.GetEnvironmentVariable("CVCARE_NOTARY_PROFILE") ?? "";

    public static bool Enabled
    {
        get
        {
            if (OperatingSystem.IsWindows() && Certificate.Length > 0)
            {
                return Certificate.Length == 40 && Certificate.All(char.IsAsciiHexDigit)
                    ? true : throw new InvalidOperationException("Expected a Windows certificate thumbprint.");
            }

            if (OperatingSystem.IsMacOS() && (Identity.Length > 0 || Profile.Length > 0))
            {
                return Identity.StartsWith("Developer ID Application: ", StringComparison.Ordinal) && Profile.Length > 0
                    ? true : throw new InvalidOperationException("Configure both Developer ID and the notarytool keychain profile.");
            }

            return false;
        }
    }

    public static void Windows(string path)
    {
        if (Enabled)
        {
            Run("signtool", "sign", "/sha1", Certificate, "/fd", "SHA256", "/tr", "http://timestamp.digicert.com",
                "/td", "SHA256", path);
            Run("signtool", "verify", "/pa", "/all", "/v", path);
        }
    }

    public static void Mac(string path)
    {
        if (Enabled)
        {
            Run("codesign", "--force", "--options", "runtime", "--timestamp", "--sign", Identity, path);
        }
        else
        {
            Run("codesign", "--force", "--sign", "-", path);
        }
    }

    public static void Notarize(string dmg)
    {
        if (!Enabled)
        {
            return;
        }

        Run("codesign", "--force", "--timestamp", "--sign", Identity, dmg);
        Run("xcrun", "notarytool", "submit", dmg, "--keychain-profile", Profile, "--wait");
        Run("xcrun", "stapler", "staple", dmg);
        Run("xcrun", "stapler", "validate", dmg);
        Run("codesign", "--verify", "--strict", dmg);
        Run("spctl", "--assess", "--type", "open", "--context", "context:primary-signature", dmg);
    }
}
