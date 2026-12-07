using MouseAssist.Core.Time;

namespace MouseAssist.Core.Input.Synthetic;

/// <summary>
/// Erzeugt deterministische Ereignisfolgen für Unit- und Replay-Tests (TESTKONZEPT.md, Abschnitt 5).
/// Die Zeit läuft nur über <see cref="Wait(TimeSpan)"/> und Bewegungen mit Dauer weiter, ist also monoton.
/// Down/Up werden auf Konsistenz geprüft; für bewusst fehlerhafte Folgen (Robustheitstests) gibt es <see cref="AppendRaw"/>.
/// Standardwerte wie die Haltedauer sind Testannahmen, keine gemessenen Nutzerwerte.
/// </summary>
public sealed class InputSequenceBuilder
{
    /// <summary>Haltedauer für <see cref="Click"/>, wenn keine angegeben ist.</summary>
    public static readonly TimeSpan DefaultHoldDuration = TimeSpan.FromMilliseconds(80);

    private readonly List<InputEvent> _events = [];
    private readonly InputOrigin _origin;
    private readonly DeviceId? _device;

    public InputSequenceBuilder(
        ScreenPoint start = default,
        MonotonicTimestamp startTime = default,
        InputOrigin origin = InputOrigin.Synthetic,
        DeviceId? device = null)
    {
        Position = start;
        Now = startTime;
        _origin = origin;
        _device = device;
    }

    public MonotonicTimestamp Now { get; private set; }

    public ScreenPoint Position { get; private set; }

    public PressedButtons Pressed { get; private set; }

    public IReadOnlyList<InputEvent> Events => _events;

    public InputSequenceBuilder Wait(TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        Now += duration;
        return this;
    }

    public InputSequenceBuilder Wait(int milliseconds) => Wait(TimeSpan.FromMilliseconds(milliseconds));

    /// <summary>Springt ohne Zwischenschritte an die Zielposition (ein Move-Ereignis).</summary>
    public InputSequenceBuilder MoveTo(ScreenPoint target)
    {
        Position = target;
        _events.Add(InputEvent.Move(Now, Position, Pressed, _origin, _device));
        return this;
    }

    public InputSequenceBuilder MoveBy(int dx, int dy) => MoveTo(Position.Offset(dx, dy));

    /// <summary>
    /// Lineare Bewegung zum Ziel in <paramref name="steps"/> gleich langen Schritten über <paramref name="duration"/>.
    /// Der letzte Schritt landet exakt auf dem Ziel.
    /// </summary>
    public InputSequenceBuilder MoveTo(ScreenPoint target, TimeSpan duration, int steps)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(steps, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);

        var start = Position;
        var startTime = Now;
        for (var i = 1; i <= steps; i++)
        {
            Now = startTime + TimeSpan.FromTicks(duration.Ticks * i / steps);
            var x = start.X + (int)Math.Round(((long)target.X - start.X) * (double)i / steps);
            var y = start.Y + (int)Math.Round(((long)target.Y - start.Y) * (double)i / steps);
            MoveTo(new ScreenPoint(x, y));
        }

        return this;
    }

    public InputSequenceBuilder Down(MouseButton button = MouseButton.Left)
    {
        if (Pressed.Contains(button))
        {
            throw new InvalidOperationException($"{button} ist bereits gedrückt.");
        }

        var after = Pressed | button.ToPressedButtons();
        _events.Add(InputEvent.ButtonDown(Now, Position, button, after, _origin, _device));
        Pressed = after;
        return this;
    }

    public InputSequenceBuilder Up(MouseButton button = MouseButton.Left)
    {
        if (!Pressed.Contains(button))
        {
            throw new InvalidOperationException($"{button} ist nicht gedrückt.");
        }

        var after = Pressed & ~button.ToPressedButtons();
        _events.Add(InputEvent.ButtonUp(Now, Position, button, after, _origin, _device));
        Pressed = after;
        return this;
    }

    /// <summary>Down, Haltedauer abwarten, Up – ohne Bewegung.</summary>
    public InputSequenceBuilder Click(MouseButton button = MouseButton.Left, TimeSpan? hold = null) =>
        Down(button).Wait(hold ?? DefaultHoldDuration).Up(button);

    /// <summary>Zwei Klicks; <paramref name="gap"/> ist die Zeit von Up1 bis Down2.</summary>
    public InputSequenceBuilder DoubleClick(TimeSpan gap, MouseButton button = MouseButton.Left, TimeSpan? hold = null) =>
        Click(button, hold).Wait(gap).Click(button, hold);

    /// <summary>
    /// Klick mit Bewegung während des Drückens (Klickdrift): Down, Bewegung um (dx, dy) während der Haltedauer, Up an der neuen Position.
    /// </summary>
    public InputSequenceBuilder ClickWithDrift(int dx, int dy, TimeSpan hold, int steps = 3, MouseButton button = MouseButton.Left) =>
        Down(button).MoveTo(Position.Offset(dx, dy), hold, steps).Up(button);

    /// <summary>Drag: Down, Bewegung zum Ziel, Up.</summary>
    public InputSequenceBuilder Drag(ScreenPoint target, TimeSpan duration, int steps = 10, MouseButton button = MouseButton.Left) =>
        Down(button).MoveTo(target, duration, steps).Up(button);

    public InputSequenceBuilder Wheel(int delta, bool horizontal = false)
    {
        _events.Add(InputEvent.Wheel(Now, Position, delta, horizontal, Pressed, _origin, _device));
        return this;
    }

    /// <summary>
    /// Hängt ein beliebiges Ereignis ohne Konsistenzprüfung an, z. B. ein Up ohne Down oder einen Zeitsprung rückwärts.
    /// Zustand (Zeit, Position, Tasten) des Builders bleibt unverändert.
    /// </summary>
    public InputSequenceBuilder AppendRaw(InputEvent inputEvent)
    {
        _events.Add(inputEvent);
        return this;
    }

    public IReadOnlyList<InputEvent> Build() => _events.ToArray();
}
