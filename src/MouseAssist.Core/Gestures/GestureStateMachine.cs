using MouseAssist.Core.Input;
using MouseAssist.Core.Time;

namespace MouseAssist.Core.Gestures;

public enum GestureState
{
    /// <summary>Keine linke Taste gedrückt, keine Haltezeit aktiv.</summary>
    Idle,

    /// <summary>Linke Taste gedrückt, kleine Bewegungen werden noch zurückgehalten.</summary>
    PressedCandidate,

    /// <summary>Bewusstes Ziehen freigegeben (oder Haltezeit abgelaufen); alles wird durchgereicht.</summary>
    Dragging,

    /// <summary>Nach dem Loslassen: kurze Haltezeit, damit ein zweiter Klick am selben Ort landet.</summary>
    Released,
}

public enum GestureDecision
{
    Pass,

    /// <summary>Bewegung verwerfen; der Zeiger bleibt stehen, die Strecke wird nicht später nachgeholt.</summary>
    SuppressMove,
}

/// <summary>
/// Klickstabilisierung (SOFTWAREPLAN §5, A01/A03). Alle Werte sind Kandidaten für die Validierung, keine Vorgaben.
/// </summary>
/// <param name="HoldRadius">Bis zu diesem Abstand (physische Pixel, aufsummierte Bewegung) wird zurückgehalten.</param>
/// <param name="HoldTime">Längstens so lange nach Down wird zurückgehalten; danach normales Verhalten.</param>
/// <param name="ReleaseHoldTime">Haltezeit nach Up für einen zweiten Klick (null = aus); nicht länger als die Doppelklickzeit wählen.</param>
public sealed record ClickStabilizationOptions(int HoldRadius, TimeSpan HoldTime, TimeSpan ReleaseHoldTime)
{
    public static ClickStabilizationOptions Off { get; } = new(0, TimeSpan.Zero, TimeSpan.Zero);

    public bool IsEnabled => HoldRadius > 0 && HoldTime > TimeSpan.Zero;
}

/// <summary>
/// Zustandsautomat Idle → PressedCandidate → Dragging oder Released → Idle. Entscheidet nur über Bewegungen:
/// Down, Up, Rad und andere Tasten werden immer durchgereicht, damit jedes Up zu seinem Down passt und keine Taste
/// hängen bleibt. Positionen sind die vom Hook gemeldeten Zielpositionen (Zeiger + Bewegung); zurückgehaltene
/// Bewegung wird aufsummiert, aber nie nachträglich als Sprung ausgegeben. Neue Optionen gelten erst ab dem nächsten
/// Idle (nie mitten in einer Geste). Nicht threadsicher; ein Aufrufer (Hook-Thread).
/// </summary>
public sealed class GestureStateMachine
{
    private ClickStabilizationOptions _options;
    private ClickStabilizationOptions? _pending;
    private ScreenPoint? _cursor;
    private MonotonicTimestamp _since;
    private long _heldX;
    private long _heldY;

    public GestureStateMachine(ClickStabilizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    public GestureState State { get; private set; }

    public ClickStabilizationOptions Options => _options;

    /// <summary>Anzahl verworfener Bewegungen (Diagnose).</summary>
    public long SuppressedMoves { get; private set; }

    /// <summary>Übernimmt neue Optionen sofort im Leerlauf, sonst beim nächsten Idle.</summary>
    public void Configure(ClickStabilizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (State == GestureState.Idle)
        {
            _options = options;
            _pending = null;
        }
        else
        {
            _pending = options;
        }
    }

    /// <summary>Fail-open: sofort nichts mehr zurückhalten. Tastenereignisse wurden ohnehin durchgereicht.</summary>
    public void Reset()
    {
        _cursor = null;
        ToIdle();
    }

    public GestureDecision Process(InputEvent input)
    {
        switch (input.Kind)
        {
            case InputEventKind.ButtonDown:
                OnDown(input);
                return GestureDecision.Pass;

            case InputEventKind.ButtonUp:
                OnUp(input);
                return GestureDecision.Pass;

            case InputEventKind.Move:
                return OnMove(input);

            default:
                return GestureDecision.Pass;
        }
    }

    private void OnDown(InputEvent input)
    {
        _cursor = input.Position;
        if (input.Button != MouseButton.Left)
        {
            // Mehrtasten: keine Stabilisierung, laufende Geste wird normal.
            if (State is GestureState.PressedCandidate)
            {
                State = GestureState.Dragging;
            }
            else if (State is GestureState.Released)
            {
                ToIdle();
            }

            return;
        }

        // Ohne Stabilisierung oder bei bereits laufendem Ziehen (Mehrtasten) wird nur durchgereicht.
        if (!_options.IsEnabled || State == GestureState.Dragging)
        {
            State = GestureState.Dragging;
            return;
        }

        State = GestureState.PressedCandidate;
        _since = input.Timestamp;
        _heldX = 0;
        _heldY = 0;
    }

    private void OnUp(InputEvent input)
    {
        _cursor = input.Position;
        if (input.Button != MouseButton.Left)
        {
            return;
        }

        if (State == GestureState.PressedCandidate && _options.ReleaseHoldTime > TimeSpan.Zero && input.PressedButtons == PressedButtons.None)
        {
            State = GestureState.Released;
            _since = input.Timestamp;
            _heldX = 0;
            _heldY = 0;
            return;
        }

        if (input.PressedButtons == PressedButtons.None)
        {
            ToIdle();
        }
    }

    private GestureDecision OnMove(InputEvent input)
    {
        if (State is not (GestureState.PressedCandidate or GestureState.Released) || _cursor is not { } cursor)
        {
            _cursor = input.Position;
            return GestureDecision.Pass;
        }

        var limit = State == GestureState.PressedCandidate ? _options.HoldTime : _options.ReleaseHoldTime;
        var heldX = _heldX + (input.Position.X - cursor.X);
        var heldY = _heldY + (input.Position.Y - cursor.Y);
        var within = (heldX * heldX) + (heldY * heldY) <= (long)_options.HoldRadius * _options.HoldRadius;

        if (within && input.Timestamp - _since < limit)
        {
            _heldX = heldX;
            _heldY = heldY;
            SuppressedMoves++;
            return GestureDecision.SuppressMove;
        }

        // Freigabe: diese Bewegung zählt ab dem stehenden Zeiger, der zurückgehaltene Anteil entfällt.
        _cursor = input.Position;
        if (State == GestureState.PressedCandidate)
        {
            State = GestureState.Dragging;
        }
        else
        {
            ToIdle();
        }

        return GestureDecision.Pass;
    }

    private void ToIdle()
    {
        State = GestureState.Idle;
        _heldX = 0;
        _heldY = 0;
        if (_pending is { } next)
        {
            _options = next;
            _pending = null;
        }
    }
}
