using MouseAssist.Windows.Settings;

namespace MouseAssist.Tests.Windows;

public class SystemPointerInfoTests
{
    [Fact]
    public void Reads_plausible_values_from_windows()
    {
        var info = SystemPointerInfo.Read();

        Assert.True(info.MonitorCount >= 1);
        Assert.True(info.VirtualScreen.Width > 0 && info.VirtualScreen.Height > 0);
        if (info.PointerSpeed is { } speed)
        {
            Assert.InRange(speed, 1, 20);
        }
    }
}
