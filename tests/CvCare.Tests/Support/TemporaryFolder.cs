using CvCare.Infrastructure.Storage;

namespace CvCare.Tests.Support;

/// <summary>A data folder of a test's own, gone when the test is.</summary>
internal sealed class TemporaryFolder : IDisposable
{
    public DataFolder Data { get; } = new(Directory.CreateTempSubdirectory("cvcare-test-").FullName);

    public void Dispose() => Directory.Delete(Data.Path, recursive: true);
}
