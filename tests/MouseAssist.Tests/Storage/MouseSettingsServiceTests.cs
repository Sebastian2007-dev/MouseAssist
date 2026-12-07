using MouseAssist.Core.Settings;
using MouseAssist.Storage.Settings;

namespace MouseAssist.Tests.Storage;

public sealed class MouseSettingsServiceTests : IDisposable
{
    private static readonly MouseSettings Original = new(500, 4, 4, 4, 4, 10, EnhancePointerPrecision: true);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mouseassist-tests-" + Guid.NewGuid().ToString("N"));

    private MouseSettingsBackupStore Backup => new(Path.Combine(_dir, "mouse-backup.json"));

    [Fact]
    public void Apply_backs_up_original_once_and_restore_brings_it_back_completely()
    {
        var access = new FakeAccess(Original);
        var service = new MouseSettingsService(access, Backup);

        Assert.Null(service.Apply(Original with { DoubleClickTimeMs = 300 }));
        Assert.Null(service.Apply(Original with { DoubleClickTimeMs = 250, EnhancePointerPrecision = false }));
        Assert.True(service.HasBackup);
        Assert.Equal(Original, Backup.Load());

        Assert.Null(service.Restore());
        Assert.Equal(Original, access.Current);
        Assert.False(service.HasBackup);
    }

    [Fact]
    public void Switch_for_ab_keeps_backup_in_both_directions()
    {
        var access = new FakeAccess(Original);
        var service = new MouseSettingsService(access, Backup);
        var tuned = Original with { DoubleClickTimeMs = 300 };
        Assert.NotNull(service.SwitchTo(Original));   // ohne Sicherung kein A/B
        Assert.Null(service.Apply(tuned));

        Assert.Null(service.SwitchTo(service.Original!));
        Assert.Equal(Original, access.Current);
        Assert.True(service.HasBackup);

        Assert.Null(service.SwitchTo(tuned));
        Assert.Equal(tuned, access.Current);
        Assert.Equal(Original, Backup.Load());
    }

    [Fact]
    public void Failed_apply_puts_previous_values_back_and_keeps_backup()
    {
        var access = new FakeAccess(Original) { FailNext = true };
        var service = new MouseSettingsService(access, Backup);

        Assert.NotNull(service.Apply(Original with { PointerSpeed = 12 }));

        Assert.Equal(Original, access.Current);
        Assert.Equal(Original, Backup.Load());
    }

    [Fact]
    public void Failed_restore_keeps_backup_for_another_try()
    {
        var access = new FakeAccess(Original);
        var service = new MouseSettingsService(access, Backup);
        service.Apply(Original with { DragWidth = 8, DragHeight = 8 });
        access.FailNext = true;

        Assert.NotNull(service.Restore());
        Assert.True(service.HasBackup);
        Assert.Null(service.Restore());
        Assert.Equal(Original, access.Current);
    }

    [Fact]
    public void Revert_to_original_counts_as_full_restore_other_states_keep_backup()
    {
        var access = new FakeAccess(Original);
        var service = new MouseSettingsService(access, Backup);
        var first = Original with { DoubleClickTimeMs = 300 };
        service.Apply(first);
        service.Apply(first with { PointerSpeed = 12 });

        Assert.Null(service.RevertTo(first));
        Assert.Equal(first, access.Current);
        Assert.True(service.HasBackup);

        Assert.Null(service.RevertTo(Original));
        Assert.False(service.HasBackup);
    }

    [Fact]
    public void Restore_without_backup_reports_and_changes_nothing()
    {
        var access = new FakeAccess(Original with { PointerSpeed = 3 });

        Assert.NotNull(new MouseSettingsService(access, Backup).Restore());
        Assert.Equal(3, access.Current.PointerSpeed);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private sealed class FakeAccess(MouseSettings initial) : IMouseSettingsAccess
    {
        public MouseSettings Current { get; private set; } = initial;

        public bool FailNext { get; set; }

        public MouseSettings Read() => Current;

        public bool Apply(MouseSettings settings)
        {
            if (FailNext)
            {
                // Teilweise übernommen, dann Fehler – wie bei einem abgelehnten SPI-Aufruf.
                FailNext = false;
                Current = Current with { DoubleClickTimeMs = settings.DoubleClickTimeMs };
                return false;
            }

            Current = settings;
            return true;
        }
    }
}
