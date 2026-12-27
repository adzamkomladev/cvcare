using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using CvCare.Application.Ports;

namespace CvCare.Infrastructure.Security;

/// <summary>Generic passwords in the user's default keychain. Each credential has a distinct account.</summary>
[SupportedOSPlatform("macos")]
internal static partial class MacKeychain
{
    private const string Security = "/System/Library/Frameworks/Security.framework/Security";
    private const string Core = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const int NotFound = -25300;
    private static readonly nint SecurityLibrary = NativeLibrary.Load(Security);
    private static readonly nint CoreLibrary = NativeLibrary.Load(Core);

    public static unsafe string? Read(string name)
    {
        using Attributes query = new();
        query.Identify(name);
        query.Set("kSecReturnData", Marshal.ReadIntPtr(NativeLibrary.GetExport(CoreLibrary, "kCFBooleanTrue")));
        int status = SecItemCopyMatching(query.Handle, out nint data);
        if (status == NotFound)
        {
            return null;
        }

        Check(status);
        try
        {
            return Encoding.UTF8.GetString(CFDataGetBytePtr(data), checked((int)CFDataGetLength(data)));
        }
        finally
        {
            CFRelease(data);
        }
    }

    public static void Write(string name, string secret)
    {
        using Attributes query = new();
        query.Identify(name);
        using Attributes changes = new();
        byte[] bytes = Encoding.UTF8.GetBytes(secret);
        nint data = CFDataCreate(0, bytes, bytes.Length);
        CryptographicOperations.ZeroMemory(bytes);
        try
        {
            changes.Set("kSecValueData", data);
            int status = SecItemUpdate(query.Handle, changes.Handle);
            if (status == NotFound)
            {
                query.Set("kSecValueData", data);
                status = SecItemAdd(query.Handle, 0);
            }

            Check(status);
        }
        finally
        {
            CFRelease(data);
        }
    }

    public static void Delete(string name)
    {
        using Attributes query = new();
        query.Identify(name);
        int status = SecItemDelete(query.Handle);
        if (status != NotFound)
        {
            Check(status);
        }
    }

    private static void Check(int status)
    {
        if (status != 0)
        {
            throw new StorageException("Couldn't access the macOS keychain. Check that it's unlocked and allow CV Care access.");
        }
    }

    private static nint Constant(string name) => Marshal.ReadIntPtr(NativeLibrary.GetExport(SecurityLibrary, name));

    // CFType callbacks retain the keys and values until the dictionary is released.
    private sealed class Attributes : IDisposable
    {
        public nint Handle { get; } = CFDictionaryCreateMutable(0, 0,
            NativeLibrary.GetExport(CoreLibrary, "kCFTypeDictionaryKeyCallBacks"),
            NativeLibrary.GetExport(CoreLibrary, "kCFTypeDictionaryValueCallBacks"));

        public void Dispose() => CFRelease(Handle);

        public void Set(string key, nint value) => CFDictionarySetValue(Handle, Constant(key), value);

        public void Identify(string name)
        {
            Set("kSecClass", Constant("kSecClassGenericPassword"));
            SetString("kSecAttrService", "CvCare");
            SetString("kSecAttrAccount", name);
        }

        private void SetString(string key, string value)
        {
            nint text = CFStringCreateWithCharacters(0, value, value.Length);
            Set(key, text);
            CFRelease(text);
        }
    }

    [LibraryImport(Security)]
    private static partial int SecItemCopyMatching(nint query, out nint result);
    [LibraryImport(Security)]
    private static partial int SecItemAdd(nint attributes, nint result);
    [LibraryImport(Security)]
    private static partial int SecItemUpdate(nint query, nint changes);
    [LibraryImport(Security)]
    private static partial int SecItemDelete(nint query);
    [LibraryImport(Core)]
    private static partial nint CFDictionaryCreateMutable(nint allocator, nint capacity, nint keys, nint values);
    [LibraryImport(Core)]
    private static partial void CFDictionarySetValue(nint dictionary, nint key, nint value);
    [LibraryImport(Core, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CFStringCreateWithCharacters(nint allocator, string chars, nint length);
    [LibraryImport(Core)]
    private static partial nint CFDataCreate(nint allocator, byte[] bytes, nint length);
    [LibraryImport(Core)]
    private static unsafe partial byte* CFDataGetBytePtr(nint data);
    [LibraryImport(Core)]
    private static partial nint CFDataGetLength(nint data);
    [LibraryImport(Core)]
    private static partial void CFRelease(nint value);
}
