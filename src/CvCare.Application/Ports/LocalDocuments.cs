using CvCare.Domain.Applications;
using CvCare.Domain.Profiles;

namespace CvCare.Application.Ports;

public sealed record BackupContents(CareerProfile Profile, Preferences Preferences, IReadOnlyList<JobApplication> Applications);

public interface ILocalDocuments
{
    int ProtectedCount { get; }
    int LegacyCount { get; }
    Task EncryptAsync(CancellationToken cancellation);
    Task BackupAsync(BackupContents contents, string path, string password, CancellationToken cancellation);
    Task<string> RecoverAsync(string path, string password, CancellationToken cancellation);
}
