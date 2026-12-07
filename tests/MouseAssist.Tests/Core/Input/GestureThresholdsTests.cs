using MouseAssist.Core.Input;
using MouseAssist.Core.Time;

namespace MouseAssist.Tests.Core.Input;

public class GestureThresholdsTests
{
    private static readonly GestureThresholds Defaults = GestureThresholds.WindowsDefaults;

    private static MonotonicTimestamp Ms(int ms) => MonotonicTimestamp.FromTimeSpan(TimeSpan.FromMilliseconds(ms));

    [Theory]
    [InlineData(499, true)]
    [InlineData(500, false)] // Gleichheit: kein Doppelklick mehr
    [InlineData(0, true)]
    [InlineData(-1, false)]
    public void Double_click_time_is_exclusive_upper_bound(int intervalMs, bool expected)
    {
        Assert.Equal(expected, Defaults.IsWithinDoubleClickTime(Ms(1000), Ms(1000 + intervalMs)));
    }

    [Theory]
    [InlineData(2, 2, true)]   // halbe Breite je Seite (4 px Rechteck)
    [InlineData(-2, -2, true)]
    [InlineData(3, 0, false)]
    [InlineData(0, -3, false)]
    public void Double_click_area_is_centered_rectangle(int dx, int dy, bool expected)
    {
        Assert.Equal(expected, Defaults.IsWithinDoubleClickArea(new ScreenPoint(100, 100), new ScreenPoint(100 + dx, 100 + dy)));
    }

    [Theory]
    [InlineData(4, 0, false)]  // genau auf der Grenze: noch kein Drag
    [InlineData(5, 0, true)]
    [InlineData(0, -5, true)]
    [InlineData(-4, 4, false)]
    public void Drag_starts_beyond_threshold_on_either_side(int dx, int dy, bool expected)
    {
        Assert.Equal(expected, Defaults.ExceedsDragArea(new ScreenPoint(0, 0), new ScreenPoint(dx, dy)));
    }

    [Fact]
    public void FormsDoubleClick_requires_time_and_area()
    {
        var p = new ScreenPoint(50, 50);

        Assert.True(Defaults.FormsDoubleClick(Ms(0), p, Ms(300), p.Offset(1, 1)));
        Assert.False(Defaults.FormsDoubleClick(Ms(0), p, Ms(600), p));
        Assert.False(Defaults.FormsDoubleClick(Ms(0), p, Ms(300), p.Offset(10, 0)));
    }

    [Fact]
    public void Invalid_values_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GestureThresholds(TimeSpan.Zero, 4, 4, 4, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GestureThresholds(TimeSpan.FromMilliseconds(500), -1, 4, 4, 4));
    }
}
