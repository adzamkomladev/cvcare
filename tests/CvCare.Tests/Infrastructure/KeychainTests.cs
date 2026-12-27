using CvCare.Application.Ports;
using CvCare.Infrastructure.Security;
using CvCare.Infrastructure.Storage;

namespace CvCare.Tests.Infrastructure;

public sealed class KeychainTests
{
    [Fact]
    public void Mac_keychain_keeps_the_document_key_across_sessions_and_handles_replacement_and_removal()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Requires the macOS keychain.");
        string account = $"CvCare/Test/{Guid.NewGuid():N}";
        ApiKeyStore keys = new(null, account);
        Assert.True(keys.CanSave);
        Assert.Null(keys.Read());
        try
        {
            byte[] plain = "sample"u8.ToArray();
            byte[] encrypted = new DocumentCipher(keys).Protect(plain, "sample.json");
            DocumentCipher reopened = new(new ApiKeyStore(null, account));
            Assert.Equal(plain, reopened.Open(encrypted, "sample.json"));
            keys.Save("  replacement ✓  ");
            Assert.Equal("replacement ✓", keys.Read());
            Assert.Equal(ApiKeySource.Saved, keys.Source);
            keys.Delete();
            Assert.Equal(ApiKeySource.None, keys.Source);
        }
        finally
        {
            keys.Delete();
        }
    }
}
