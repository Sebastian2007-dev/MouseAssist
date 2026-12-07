using MouseAssist.Core.Gestures;
using MouseAssist.Core.Input;

namespace MouseAssist.Core.Assist;

/// <summary>
/// Spielt aufgezeichnete Ereignisse (Zeigerpositionen ohne Dienst) so ab, wie der Hintergrunddienst sie verändern
/// würde (A11): Klickstabilisierung wie im Hook vor der Formung, danach Drehung/Verstärkung/Bremse über
/// <see cref="PointerShaper"/>. Ergebnis sind die Ereignisse am simulierten Zeiger; Tasten bleiben erhalten, nur ihre
/// Position folgt dem Zeiger. Offene Schleife: dass Nutzer mit Dienst anders nachkorrigieren, bildet das nicht ab.
/// </summary>
public static class AssistReplay
{
    public static IReadOnlyList<InputEvent> Run(IReadOnlyList<InputEvent> recorded, AssistProfile profile)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        ArgumentNullException.ThrowIfNull(profile);
        if (!profile.IsActive || recorded.Count == 0)
        {
            return recorded;
        }

        var machine = new GestureStateMachine(profile.Click?.ToOptions() ?? ClickStabilizationOptions.Off);
        var shaper = profile.ShapesMovement ? new PointerShaper(profile) : null;
        var output = new List<InputEvent>(recorded.Count);
        var cursor = recorded[0].Position;
        var last = recorded[0].Position;

        foreach (var e in recorded)
        {
            var (dx, dy) = (e.Position.X - last.X, e.Position.Y - last.Y);
            last = e.Position;
            switch (e.Kind)
            {
                case InputEventKind.Move:
                    var reported = cursor.Offset(dx, dy);
                    if (machine.Process(InputEvent.Move(e.Timestamp, reported, e.PressedButtons, e.Origin, e.Device)) == GestureDecision.SuppressMove)
                    {
                        continue;
                    }

                    var (ox, oy) = shaper?.Shape(dx, dy, e.Timestamp.Ticks / TimeSpan.TicksPerMillisecond) ?? (dx, dy);
                    cursor = cursor.Offset(ox, oy);
                    output.Add(InputEvent.Move(e.Timestamp, cursor, e.PressedButtons, e.Origin, e.Device));
                    break;

                case InputEventKind.ButtonDown:
                    cursor = Follow(cursor, dx, dy, shaper, e);
                    var down = InputEvent.ButtonDown(e.Timestamp, cursor, e.Button, e.PressedButtons, e.Origin, e.Device);
                    machine.Process(down);
                    output.Add(down);
                    break;

                case InputEventKind.ButtonUp:
                    cursor = Follow(cursor, dx, dy, shaper, e);
                    var up = InputEvent.ButtonUp(e.Timestamp, cursor, e.Button, e.PressedButtons, e.Origin, e.Device);
                    machine.Process(up);
                    output.Add(up);
                    break;

                default:
                    output.Add(InputEvent.Wheel(e.Timestamp, cursor, e.WheelDelta, e.Kind == InputEventKind.HorizontalWheel, e.PressedButtons, e.Origin, e.Device));
                    break;
            }
        }

        return output;
    }

    /// <summary>Aufzeichnungen enthalten nicht jede Bewegung; ein Versatz am Tastenereignis gilt als Bewegung davor.</summary>
    private static ScreenPoint Follow(ScreenPoint cursor, int dx, int dy, PointerShaper? shaper, InputEvent e)
    {
        if (dx == 0 && dy == 0)
        {
            return cursor;
        }

        var (ox, oy) = shaper?.Shape(dx, dy, e.Timestamp.Ticks / TimeSpan.TicksPerMillisecond) ?? (dx, dy);
        return cursor.Offset(ox, oy);
    }
}
