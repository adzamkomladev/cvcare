using System.Text;
using System.Text.Json.Nodes;
using CvCare.Application;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Jobs;
using CvCare.Domain.Practice;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class ProtectionTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static DataFolder Secured(string path) =>
        new(path, new DocumentCipher(new FakeKeys(Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)))));

    [Fact]
    public async Task Migrating_preserves_every_byte_of_the_validated_original()
    {
        using TemporaryFolder temp = new();
        await new ProfileStore(temp.Data).SaveAsync(Sample.Profile, Token);
        DataFolder folder = Secured(temp.Data.Path);
        string path = folder.ProfileFile;
        await File.AppendAllTextAsync(path, "  ", Token);
        byte[] original = await File.ReadAllBytesAsync(path, Token);
        await new ProfileStore(folder).LoadAsync(Token);
        await folder.Documents.EncryptAsync(Token);
        byte[] encrypted = await File.ReadAllBytesAsync(path, Token);
        Assert.Equal(original, folder.Cipher!.Open(encrypted, Path.GetFileName(path)));
    }

    [Fact]
    public async Task A_cancelled_migration_or_unavailable_keyring_leaves_the_original_in_place()
    {
        using TemporaryFolder temp = new();
        await new ProfileStore(temp.Data).SaveAsync(Sample.Profile, Token);
        DataFolder folder = new(temp.Data.Path, new DocumentCipher(new FakeKeys("unavailable")));
        byte[] original = await File.ReadAllBytesAsync(folder.ProfileFile, Token);
        await new ProfileStore(folder).LoadAsync(Token);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => folder.Documents.EncryptAsync(new(true)));
        await Assert.ThrowsAsync<StorageException>(() => folder.Documents.EncryptAsync(Token));
        Assert.Equal(1, folder.Documents.LegacyCount);
        Assert.Equal(original, await File.ReadAllBytesAsync(folder.ProfileFile, Token));
        Assert.Empty(Directory.GetFiles(folder.Path, "*.tmp"));
    }

    [Fact]
    public async Task Migration_counts_valid_files_and_leaves_unreadable_ones_intact()
    {
        using TemporaryFolder temp = new();
        await new ProfileStore(temp.Data).SaveAsync(Sample.Profile, Token);
        await new PreferencesStore(temp.Data).SaveAsync(new Preferences(), Token);
        JobApplication job = JobApplication.Start(new JobPosting(Sample.AdvertText), Sample.Brief, Sample.Cv, DateTimeOffset.UtcNow);
        await new ApplicationStore(temp.Data).SaveAsync(job, Token);
        DataFolder folder = Secured(temp.Data.Path);
        string bad = Path.Combine(folder.ApplicationsFolder, "bad.json");
        await File.WriteAllTextAsync(bad, "broken", Token);
        using Workspace workspace = new(new ProfileStore(folder), new ApplicationStore(folder),
            new PreferencesStore(folder), TimeProvider.System);
        await workspace.LoadAsync(Token);
        Assert.Equal(1, workspace.Unreadable);
        Assert.Equal(3, folder.Documents.LegacyCount);
        Assert.Equal(0, folder.Documents.ProtectedCount);
        await workspace.SaveProfileAsync(Sample.Profile, Token);
        Assert.Equal(2, folder.Documents.LegacyCount);
        await workspace.EncryptAsync(folder.Documents, Token);
        Assert.Equal(0, folder.Documents.LegacyCount);
        Assert.Equal(3, folder.Documents.ProtectedCount);
        Assert.Equal("broken", await File.ReadAllTextAsync(bad, Token));
        await workspace.DeleteAsync(job.Id, Token);
        Assert.Equal(2, folder.Documents.ProtectedCount);
    }

    [Fact]
    public async Task Recovery_uses_the_new_key_and_never_overwrites_the_originals()
    {
        using TemporaryFolder temp = new();
        DataFolder original = Secured(temp.Data.Path);
        DataFolder recipient = Secured(temp.Data.Path);
        const string Passphrase = "only a test passphrase";
        string path = Path.Combine(temp.Data.Path, "backup.cvcare");
        JobApplication job = JobApplication.Start(new JobPosting(Sample.AdvertText), Sample.Brief, Sample.Cv, DateTimeOffset.UtcNow);
        job = SubmissionRecord.Confirm(job.MoveTo(ApplicationStatus.Applied, DateTimeOffset.UtcNow),
            SentVersion.Checked, TemplateCatalog.Default(new()), DateTimeOffset.UtcNow)
            with
        {
            Next = new(ReminderKind.FollowUp, new DateOnly(2027, 1, 4)),
            Practice = Notes("My private answer"),
        };
        await new ProfileStore(original).SaveAsync(Sample.Profile, Token);
        Opportunity source = new("Engineer at Example", "https://example.org/jobs/15", "Closes 2030-05-08.");
        var saved = AdvertCheck.Observe(source, "Engineer at Example\nSecretSkill required. Closes 2030-05-04.", DateTimeOffset.UtcNow);
        JobPreferences profile = new(Guid.NewGuid(), "PrivateShortlist", [new(JobField.Workplace, ImportanceLevel.Required, "Remote")]);
        saved = saved with { Conditions = saved.Conditions!.Correct(JobField.Workplace, "Hybrid") };
        await new PreferencesStore(original).SaveAsync(new Preferences
        {
            Appearance = Appearance.Dark, SavedJobs = [saved], JobProfiles = [profile],
        }, Token);
        await new ApplicationStore(original).SaveAsync(job, Token);
        using Workspace workspace = new(new ProfileStore(original), new ApplicationStore(original),
            new PreferencesStore(original), TimeProvider.System);
        await workspace.LoadAsync(Token);
        Assert.Null(workspace.History.Find(job.Id));
        byte[] previous = await File.ReadAllBytesAsync(original.ProfileFile, Token);
        await workspace.BackupAsync(original.Documents, path, Passphrase, Token);
        byte[] bytes = await File.ReadAllBytesAsync(path, Token);
        Assert.True(bytes.AsSpan().IndexOf("Ada Example"u8) < 0);
        await Assert.ThrowsAsync<StorageException>(() => recipient.Documents.RecoverAsync(path, "incorrect", Token));
        string recovered = await recipient.Documents.RecoverAsync(path, Passphrase, Token);
        DataFolder folder = new(recovered, recipient.Cipher);
        Assert.True(DocumentCipher.Encrypted(await File.ReadAllBytesAsync(folder.ProfileFile, Token)));
        Assert.Equivalent(Sample.Profile, await new ProfileStore(folder).LoadAsync(Token), strict: true);
        var recoveredPreferences = await new PreferencesStore(folder).LoadAsync(Token);
        Assert.Equal(Appearance.Dark, recoveredPreferences.Appearance);
        Assert.True(bytes.AsSpan().IndexOf("SecretSkill"u8) < 0);
        Assert.True(bytes.AsSpan().IndexOf("PrivateShortlist"u8) < 0);
        Assert.Equivalent(profile, Assert.Single(recoveredPreferences.JobProfiles), strict: true);
        Assert.Equivalent(saved.Conditions, Assert.Single(recoveredPreferences.SavedJobs).Conditions, strict: true);
        Assert.Equivalent(saved.Check, Assert.Single(recoveredPreferences.SavedJobs).Check, strict: true);
        var restored = Assert.Single((await new ApplicationStore(folder).ListAsync(Token)).Applications);
        Assert.Equal(job.Id, restored.Id);
        Assert.Equal(job.Next, restored.Next);
        Assert.Equal(job.Changes, restored.Changes);
        Assert.Equivalent(job.Practice, restored.Practice, strict: true);
        Assert.Equivalent(job.Sent, restored.Sent, strict: true);
        Assert.Equal(previous, await File.ReadAllBytesAsync(original.ProfileFile, Token));
        bytes[^1] ^= 1;
        await File.WriteAllBytesAsync(path, bytes, Token);
        await Assert.ThrowsAsync<StorageException>(() => recipient.Documents.RecoverAsync(path, Passphrase, Token));
    }

    private static PracticeSheet Notes(string answer) => new(PracticeCopy.Checked, InterviewFocus.Behavioural,
        DateTimeOffset.UnixEpoch, [.. Enumerable.Repeat(new PracticeNote("How?", answer, false), 5)]);

    [Fact]
    public async Task Escaped_sheet_size_is_bounded_and_failed_replacement_leaves_the_previous_notes()
    {
        using TemporaryFolder temp = new();
        DataFolder original = Secured(temp.Data.Path);
        ApplicationStore store = new(original);
        var job = JobApplication.Start(new(Sample.AdvertText), Sample.Brief, Sample.Cv, DateTimeOffset.UtcNow)
            with { Practice = Notes("private example") };
        await store.SaveAsync(job, Token);
        var large = job with { Practice = Notes(new string('漢', 2000)) };
        await Assert.ThrowsAsync<StorageException>(() => store.SaveAsync(large, Token));
        Assert.Equivalent(job.Practice, (await store.GetAsync(job.Id, Token))!.Practice);
        await store.SaveAsync(job with { Practice = null }, Token);
        Assert.Null((await store.GetAsync(job.Id, Token))!.Practice);
    }

    [Fact]
    public async Task A_protected_pre_practice_listing_is_enriched_only_in_memory()
    {
        using TemporaryFolder temp = new();
        DataFolder folder = Secured(temp.Data.Path);
        var store = new ApplicationStore(folder);
        var now = DateTimeOffset.Now;
        var job = JobApplication.Start(new(Sample.AdvertText), Sample.Brief, Sample.Cv, now)
            .MoveTo(ApplicationStatus.Applied, now).MoveTo(ApplicationStatus.Interviewing, now);
        await store.SaveAsync(job, Token);
        string path = Assert.Single(Directory.GetFiles(folder.ApplicationsFolder));
        string name = Path.GetFileName(path);
        byte[] bytes = await File.ReadAllBytesAsync(path, Token);
        JsonNode document = JsonNode.Parse(folder.Cipher!.Open(bytes, name))!;
        Assert.True(document["listing"]!.AsObject().Remove("outcome"));
        Assert.True(document["data"]!.AsObject().Remove("practice"));
        byte[] old = folder.Cipher.Protect(Encoding.UTF8.GetBytes(document.ToJsonString()), name);
        await File.WriteAllBytesAsync(path, old, Token);
        using Workspace workspace = new(new ProfileStore(folder), store, new PreferencesStore(folder), TimeProvider.System);
        await workspace.LoadAsync(Token);
        Assert.Null(Assert.Single(workspace.Applications).Outcome);
        await workspace.ReadOutcomesAsync(_ => { }, Token);
        Assert.True(Assert.Single(workspace.Applications).Outcome?.Interviewed);
        Assert.Null(workspace.History.Find(job.Id));
        Assert.Equal(old, await File.ReadAllBytesAsync(path, Token));
    }
}
