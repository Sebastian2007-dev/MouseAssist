using MouseAssist.Core.Time;

namespace MouseAssist.Core.Input;

/// <summary>
/// Plattformunabhängiges Mausereignis (SOFTWAREPLAN.md, Abschnitt 6).
/// Enthält bewusst keine Fenstertitel, Dateinamen oder Tastatureingaben.
/// Erzeugung nur über die Factory-Methoden, die die Konsistenz von Taste und Tastenstatus prüfen.
/// </summary>
public readonly record struct InputEvent
{
    private InputEvent(
        MonotonicTimestamp timestamp,
        InputEventKind kind,
        ScreenPoint position,
        MouseButton button,
        PressedButtons pressedButtons,
        int wheelDelta,
        InputOrigin origin,
        DeviceId? device)
    {
        Timestamp = timestamp;
        Kind = kind;
        Position = position;
        Button = button;
        PressedButtons = pressedButtons;
        WheelDelta = wheelDelta;
        Origin = origin;
        Device = device;
    }

    public MonotonicTimestamp Timestamp { get; }

    public InputEventKind Kind { get; }

    /// <summary>Zeigerposition zum Zeitpunkt des Ereignisses.</summary>
    public ScreenPoint Position { get; }

    /// <summary>Betroffene Taste bei Down/Up, sonst <see cref="MouseButton.None"/>.</summary>
    public MouseButton Button { get; }

    /// <summary>Gedrückte Tasten unmittelbar nach dem Ereignis.</summary>
    public PressedButtons PressedButtons { get; }

    /// <summary>Raddrehung in Windows-Einheiten (120 = eine Rasterstufe), sonst 0.</summary>
    public int WheelDelta { get; }

    public InputOrigin Origin { get; }

    public DeviceId? Device { get; }

    public static InputEvent Move(
        MonotonicTimestamp timestamp,
        ScreenPoint position,
        PressedButtons pressedButtons = PressedButtons.None,
        InputOrigin origin = InputOrigin.Physical,
        DeviceId? device = null) =>
        new(timestamp, InputEventKind.Move, position, MouseButton.None, pressedButtons, 0, origin, device);

    /// <param name="pressedAfter">Gedrückte Tasten nach dem Ereignis; muss <paramref name="button"/> enthalten.</param>
    public static InputEvent ButtonDown(
        MonotonicTimestamp timestamp,
        ScreenPoint position,
        MouseButton button,
        PressedButtons pressedAfter,
        InputOrigin origin = InputOrigin.Physical,
        DeviceId? device = null)
    {
        RequireButton(button);
        if (!pressedAfter.Contains(button))
        {
            throw new ArgumentException($"Nach ButtonDown muss {button} als gedrückt gelten.", nameof(pressedAfter));
        }

        return new(timestamp, InputEventKind.ButtonDown, position, button, pressedAfter, 0, origin, device);
    }

    /// <param name="pressedAfter">Gedrückte Tasten nach dem Ereignis; darf <paramref name="button"/> nicht enthalten.</param>
    public static InputEvent ButtonUp(
        MonotonicTimestamp timestamp,
        ScreenPoint position,
        MouseButton button,
        PressedButtons pressedAfter,
        InputOrigin origin = InputOrigin.Physical,
        DeviceId? device = null)
    {
        RequireButton(button);
        if (pressedAfter.Contains(button))
        {
            throw new ArgumentException($"Nach ButtonUp darf {button} nicht mehr als gedrückt gelten.", nameof(pressedAfter));
        }

        return new(timestamp, InputEventKind.ButtonUp, position, button, pressedAfter, 0, origin, device);
    }

    public static InputEvent Wheel(
        MonotonicTimestamp timestamp,
        ScreenPoint position,
        int delta,
        bool horizontal = false,
        PressedButtons pressedButtons = PressedButtons.None,
        InputOrigin origin = InputOrigin.Physical,
        DeviceId? device = null)
    {
        if (delta == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), delta, "Radereignis ohne Drehung.");
        }

        var kind = horizontal ? InputEventKind.HorizontalWheel : InputEventKind.VerticalWheel;
        return new(timestamp, kind, position, MouseButton.None, pressedButtons, delta, origin, device);
    }

    private static void RequireButton(MouseButton button)
    {
        if (button == MouseButton.None || !Enum.IsDefined(button))
        {
            throw new ArgumentOutOfRangeException(nameof(button), button, "Down/Up benötigt eine konkrete Maustaste.");
        }
    }
}
