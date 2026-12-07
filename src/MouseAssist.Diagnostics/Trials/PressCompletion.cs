using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Clicks;

namespace MouseAssist.Diagnostics.Trials;

public static class PressCompletion
{
    /// <summary>
    /// true, wenn mindestens <paramref name="minimumPresses"/> Drücke (beliebige Taste) losgelassen sind, keine Taste
    /// mehr gedrückt ist und seit dem letzten Up mindestens <paramref name="settleTime"/> vergangen ist.
    /// Die Wartezeit fängt weitere Klicks noch im selben Versuch auf.
    /// </summary>
    public static bool IsSettled(IReadOnlyList<ButtonPress> presses, int minimumPresses, MonotonicTimestamp now, TimeSpan settleTime)
    {
        ArgumentNullException.ThrowIfNull(presses);
        if (presses.Count < minimumPresses || presses.Count == 0 || presses.Any(p => !p.IsReleased))
        {
            return false;
        }

        return now - presses.Max(p => p.UpTime!.Value) >= settleTime;
    }
}
