using MouseAssist.Core.Input;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Trials;

namespace MouseAssist.Diagnostics.Clicks;

/// <summary>
/// Entscheidet, wann ein Versuch abgeschlossen ist: erwartete Anzahl Drücke (beliebige Taste) losgelassen,
/// keine Taste mehr gedrückt und seit dem letzten Up mindestens <paramref name="settleTime"/> vergangen.
/// Die Wartezeit fängt weitere Klicks (z. B. ein ungewollter zweiter Klick) noch im selben Versuch auf.
/// Es gibt kein Zeitlimit für den Beginn: keine erzwungene Geschwindigkeit (TESTKONZEPT.md, Abschnitt 2).
/// </summary>
public static class ClickTrialCompletion
{
    public static bool IsComplete(
        ClickTaskKind kind,
        IReadOnlyList<InputEvent> events,
        MonotonicTimestamp now,
        GestureThresholds thresholds,
        TimeSpan settleTime)
    {
        return PressCompletion.IsSettled(ButtonPressExtractor.Extract(events, thresholds), kind.ExpectedPressCount(), now, settleTime);
    }
}
