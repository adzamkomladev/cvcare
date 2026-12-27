using CvCare.Application.Ports;
using CvCare.Domain.Profiles;

namespace CvCare.Infrastructure.Storage;

public sealed class ProfileStore(DataFolder folder) : IProfileStore
{
    private readonly DocumentFile<CareerProfile> _file =
        new(folder.ProfileFile, StorageJson.Default.DocumentCareerProfile, folder.Cipher);

    public async Task<CareerProfile> LoadAsync(CancellationToken cancellation) =>
        await _file.ReadAsync(cancellation) ?? CareerProfile.Empty;

    public Task SaveAsync(CareerProfile profile, CancellationToken cancellation) =>
        _file.WriteAsync(profile, cancellation);
}
