using MouseAssist.Core.Settings;
using MouseAssist.Windows.Settings;

namespace MouseAssist.Tests.Windows;

/// <summary>
/// W03 am echten System: ändert alle sieben Werte und stellt sie wieder her. Ändert kurz globale Einstellungen,
/// daher nur mit MOUSEASSIST_SYSTEM_TESTS=1; sonst ohne Wirkung bestanden.
/// </summary>
public sealed class NativeMouseSettingsSystemTests
{
    private static bool Enabled => Environment.GetEnvironmentVariable("MOUSEASSIST_SYSTEM_TESTS") == "1";

    [Fact]
    public void Read_gives_plausible_values()
    {
        var s = new NativeMouseSettings().Read();

        Assert.InRange(s.DoubleClickTimeMs, 1, 5000);
        Assert.InRange(s.PointerSpeed, MouseSettings.MinPointerSpeed, MouseSettings.MaxPointerSpeed);
        Assert.True(s.DragWidth >= 0 && s.DoubleClickWidth >= 0);
    }

    [Fact]
    public void Apply_and_restore_round_trip_changes_every_value_and_brings_all_back()
    {
        if (!Enabled)
        {
            return;
        }

        var access = new NativeMouseSettings();
        var original = access.Read();
        var changed = new MouseSettings(
            original.DoubleClickTimeMs == 640 ? 660 : 640,
            original.DoubleClickWidth + 2,
            original.DoubleClickHeight + 2,
            original.DragWidth + 2,
            original.DragHeight + 2,
            original.PointerSpeed == 11 ? 9 : 11,
            !original.EnhancePointerPrecision);
        try
        {
            Assert.True(access.Apply(changed));
            Assert.Equal(changed, access.Read());
        }
        finally
        {
            Assert.True(access.Apply(original));
        }

        Assert.Equal(original, access.Read());
    }
}
