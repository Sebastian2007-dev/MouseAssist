using MouseAssist.Core.Settings;
using MouseAssist.Storage.Settings;

namespace MouseAssist.Tests.Storage;

public sealed class MouseSettingsBackupStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mouseassist-tests-" + Guid.NewGuid().ToString("N"));

    private MouseSettingsBackupStore Store => new(Path.Combine(_dir, "mouse-backup.json"));

    [Fact]
    public void First_backup_is_kept_so_the_original_state_survives_further_changes()
    {
        var original = new MouseSettings(500, 4, 4, 4, 4, 10, true);
        var store = Store;

        Assert.Null(store.Load());
        Assert.True(store.SaveIfAbsent(original));
        Assert.True(store.SaveIfAbsent(original with { DoubleClickTimeMs = 300 }));

        Assert.Equal(original, store.Load());
        store.Delete();
        Assert.False(store.Exists);
    }

    [Fact]
    public void Corrupt_backup_reads_as_missing()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "mouse-backup.json"), "{kaputt");

        Assert.Null(Store.Load());
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
