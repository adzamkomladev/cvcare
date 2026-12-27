using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace CvCare.Infrastructure.Security;

/// <summary>Windows Credential Manager: secrets encrypted for the signed-in user, who can see and remove them in
/// Control Panel.</summary>
[SupportedOSPlatform("windows")]
internal static partial class WindowsCredentials
{
    private const uint GenericCredential = 1;
    private const uint KeepOnThisMachine = 2;
    private const int NotFound = 1168;

    public static unsafe string? Read(string name)
    {
        if (!CredRead(name, GenericCredential, 0, out Credential* found))
        {
            int error = Marshal.GetLastPInvokeError();
            return error == NotFound ? null : throw new Win32Exception(error);
        }

        try
        {
            return Encoding.UTF8.GetString(found->Secret, (int)found->SecretSize);
        }
        finally
        {
            CredFree(found);
        }
    }

    public static unsafe void Write(string name, string secret)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(secret);
        fixed (char* target = name)
        fixed (byte* blob = bytes)
        {
            Credential credential = new()
            {
                Type = GenericCredential,
                TargetName = target,
                Secret = blob,
                SecretSize = (uint)bytes.Length,
                Persist = KeepOnThisMachine,
            };
            if (!CredWrite(&credential, 0))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }
        }
    }

    public static void Delete(string name)
    {
        if (!CredDelete(name, GenericCredential, 0) && Marshal.GetLastPInvokeError() is var error and not NotFound)
        {
            throw new Win32Exception(error);
        }
    }

    [LibraryImport("advapi32", EntryPoint = "CredReadW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool CredRead(string name, uint type, uint flags, out Credential* credential);

    [LibraryImport("advapi32", EntryPoint = "CredWriteW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool CredWrite(Credential* credential, uint flags);

    [LibraryImport("advapi32", EntryPoint = "CredDeleteW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredDelete(string name, uint type, uint flags);

    [LibraryImport("advapi32")]
    private static unsafe partial void CredFree(Credential* credential);

    /// <summary>CREDENTIALW, field for field.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct Credential
    {
        public uint Flags;
        public uint Type;
        public char* TargetName;
        public char* Comment;
        public long LastWritten;
        public uint SecretSize;
        public byte* Secret;
        public uint Persist;
        public uint AttributeCount;
        public void* Attributes;
        public char* TargetAlias;
        public char* UserName;
    }
}
