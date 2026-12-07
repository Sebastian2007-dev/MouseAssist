using MouseAssist.Core.Input;

namespace MouseAssist.Core.Gestures;

/// <summary>
/// Spielt physische Ereignisse (absolute Positionen ohne Filter) durch den Automaten und bildet nach, was ein
/// Low-Level-Hook sähe: Windows meldet Zeiger + Bewegung; verworfene Bewegungen lassen den Zeiger stehen. Ergebnis
/// sind die Ereignisse am tatsächlichen Zeiger – damit lassen sich aufgezeichnete Tests mit Kandidatenwerten neu
/// auswerten (A07) und Eigenschaften wie „kein Sprung“ prüfen.
/// </summary>
public static class GestureReplay
{
    public static GestureReplayResult Run(IEnumerable<InputEvent> physical, ClickStabilizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(physical);
        var machine = new GestureStateMachine(options);
        var output = new List<InputEvent>();
        var decisions = new List<GestureDecision>();
        ScreenPoint? lastPhysical = null;
        ScreenPoint? cursor = null;

        foreach (var e in physical)
        {
            var current = cursor ?? e.Position;
            var delta = lastPhysical is { } last ? (X: e.Position.X - last.X, Y: e.Position.Y - last.Y) : (X: 0, Y: 0);
            lastPhysical = e.Position;
            var reported = cursor is null ? e.Position : current.Offset(delta.X, delta.Y);

            var hookEvent = e.Kind switch
            {
                InputEventKind.Move => InputEvent.Move(e.Timestamp, reported, e.PressedButtons, e.Origin, e.Device),
                InputEventKind.ButtonDown => InputEvent.ButtonDown(e.Timestamp, current, e.Button, e.PressedButtons, e.Origin, e.Device),
                InputEventKind.ButtonUp => InputEvent.ButtonUp(e.Timestamp, current, e.Button, e.PressedButtons, e.Origin, e.Device),
                _ => InputEvent.Wheel(e.Timestamp, current, e.WheelDelta, e.Kind == InputEventKind.HorizontalWheel, e.PressedButtons, e.Origin, e.Device),
            };

            var decision = machine.Process(hookEvent);
            decisions.Add(decision);
            if (decision == GestureDecision.Pass)
            {
                output.Add(hookEvent);
                cursor = hookEvent.Kind == InputEventKind.Move ? hookEvent.Position : current;
            }
            else
            {
                cursor = current;
            }
        }

        return new GestureReplayResult(output, decisions, machine.SuppressedMoves);
    }
}

/// <param name="Output">Durchgereichte Ereignisse mit den Positionen, die Anwendungen sehen.</param>
/// <param name="Decisions">Entscheidung je Eingangsereignis.</param>
public sealed record GestureReplayResult(IReadOnlyList<InputEvent> Output, IReadOnlyList<GestureDecision> Decisions, long SuppressedMoves);
