using MouseAssist.Windows.Settings;

namespace MouseAssist.Tests.Windows;

public class SystemGestureThresholdsTests
{
    [Fact]
    public void Reads_plausible_values_from_windows()
    {
        var thresholds = SystemGestureThresholds.Read();

        Assert.InRange(thresholds.DoubleClickTime, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(5000));
        Assert.True(thresholds.DoubleClickWidth > 0);
        Assert.True(thresholds.DragWidth > 0);
    }
}
