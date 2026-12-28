using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace CvCare.Infrastructure.Updates;

/// <summary>Read the signer from the same policy state that WinVerifyTrust verified, including for MSI files.</summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class WindowsPublisher
{
    public static string? Fingerprint(string path)
    {
        Guid action = new("00AAC56B-CD44-11D0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2
        fixed (char* name = path)
        {
            FileInfo file = new() { Size = (uint)sizeof(FileInfo), Path = name };
            TrustData data = new()
            {
                Size = (uint)sizeof(TrustData),
                UiChoice = 2, // WTD_UI_NONE
                UnionChoice = 1, // WTD_CHOICE_FILE
                File = &file,
                StateAction = 1, // WTD_STATEACTION_VERIFY
                Flags = 0x80, // WTD_REVOCATION_CHECK_CHAIN_EXCLUDE_ROOT
            };
            try
            {
                if (WinVerifyTrust(-1, &action, &data) != 0 || data.State == 0)
                {
                    return null;
                }

                nint provider = WTHelperProvDataFromStateData(data.State);
                nint signer = provider == 0 ? 0 : WTHelperGetProvSignerFromChain(provider, 0, 0, 0);
                ProviderCert* leaf = signer == 0 ? null : WTHelperGetProvCertFromChain(signer, 0);
                if (leaf == null || leaf->Cert == null || leaf->Cert->Length is 0 or > 1_000_000)
                {
                    return null;
                }

                return Convert.ToHexString(SHA256.HashData(new ReadOnlySpan<byte>(
                    leaf->Cert->Bytes, (int)leaf->Cert->Length)));
            }
            finally
            {
                data.StateAction = 2; // WTD_STATEACTION_CLOSE
                _ = WinVerifyTrust(-1, &action, &data);
            }
        }
    }

    [LibraryImport("wintrust.dll")]
    private static partial int WinVerifyTrust(nint window, Guid* action, TrustData* data);

    [LibraryImport("wintrust.dll")]
    private static partial nint WTHelperProvDataFromStateData(nint state);

    [LibraryImport("wintrust.dll")]
    private static partial nint WTHelperGetProvSignerFromChain(nint provider, uint index, int counter, uint counterIndex);

    [LibraryImport("wintrust.dll")]
    private static partial ProviderCert* WTHelperGetProvCertFromChain(nint signer, uint index);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInfo
    {
        public uint Size;
        public char* Path;
        public nint Handle, Subject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        public uint Size;
        public nint Policy, Client;
        public uint UiChoice, Revocation, UnionChoice;
        public FileInfo* File;
        public uint StateAction;
        public nint State, Url;
        public uint Flags, Context;
        public nint Settings;
    }

    // Prefixes of CRYPT_PROVIDER_CERT and CERT_CONTEXT. The trust provider owns both.
    [StructLayout(LayoutKind.Sequential)]
    private struct ProviderCert
    {
        public uint Size;
        public CertContext* Cert;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CertContext
    {
        public uint Encoding;
        public byte* Bytes;
        public uint Length;
    }
}
