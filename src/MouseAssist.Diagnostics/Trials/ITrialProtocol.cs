using MouseAssist.Core.Input;
using MouseAssist.Core.Time;

namespace MouseAssist.Diagnostics.Trials;

/// <summary>
/// Legt für eine Aufgabenart fest, wann ein Versuch abgeschlossen ist und wie er bewertet wird.
/// </summary>
/// <typeparam name="TLayout">Platzierung der Ziele in Bildschirmpixeln, von der Oberfläche festgelegt.</typeparam>
public interface ITrialProtocol<in TSpec, in TLayout, out TEvaluation>
{
    bool IsComplete(TSpec spec, TLayout layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now);

    TEvaluation Evaluate(TSpec spec, TLayout layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now);
}
