using MouseAssist.Core.Input;
using MouseAssist.Core.Input.Synthetic;
using MouseAssist.Core.Time;

namespace MouseAssist.Tests.Diagnostics.Clicks;

internal static class ClickTestData
{
    public static readonly GestureThresholds Thresholds = GestureThresholds.WindowsDefaults;

    /// <summary>Ziel 100×100 bei (100, 100); Mitte (150, 150).</summary>
    public static readonly ScreenRect Target = new(100, 100, 100, 100);

    public static InputSequenceBuilder AtTarget() => new(Target.Center);

    public static InputSequenceBuilder At(int x, int y) => new(new ScreenPoint(x, y));

    public static MonotonicTimestamp Ms(int ms) => MonotonicTimestamp.FromTimeSpan(TimeSpan.FromMilliseconds(ms));
}
