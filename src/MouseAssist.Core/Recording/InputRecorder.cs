using MouseAssist.Core.Input;
using MouseAssist.Core.Time;

namespace MouseAssist.Core.Recording;

/// <summary>
/// Zeichnet Mausereignisse nur während einer ausdrücklich gestarteten Aufnahme auf (SOFTWAREPLAN.md, Abschnitt 6:
/// Rohdaten standardmäßig nur während expliziter Tests). Die Quelle bestimmt der Aufrufer; der Rekorder selbst
/// installiert keine globalen Hooks.
/// <para>
/// Down/Up werden über einen <see cref="ButtonStateTracker"/> konsistent gehalten. Widersprüchliche Meldungen
/// werden verworfen und gezählt statt eine Ausnahme auszulösen, damit die Aufzeichnung nie die Eingabe stört.
/// Bei Erreichen der Kapazität endet die Aufnahme (begrenzter Speicher).
/// </para>
/// Threadsicher; Ereignisse werden in Aufrufreihenfolge gespeichert.
/// </summary>
public sealed class InputRecorder
{
    public const int DefaultCapacity = 200_000;

    private readonly Lock _gate = new();
    private readonly List<InputEvent> _events = [];
    private readonly ButtonStateTracker _buttons = new();

    public InputRecorder(int capacity = DefaultCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        Capacity = capacity;
    }

    public int Capacity { get; }

    public bool IsRecording { get { lock (_gate) { return _isRecording; } } }

    public int Count { get { lock (_gate) { return _events.Count; } } }

    /// <summary>Aufnahme wurde beendet, weil <see cref="Capacity"/> erreicht war.</summary>
    public bool CapacityReached { get { lock (_gate) { return _capacityReached; } } }

    /// <summary>Verworfene Down/Up-Meldungen, die nicht zum Tastenstatus passten (z. B. Up ohne Down).</summary>
    public int DiscardedInconsistentCount { get { lock (_gate) { return _discardedInconsistent; } } }

    /// <summary>Gesten, die ohne Up abgebrochen wurden (z. B. Fokus- oder Capture-Verlust).</summary>
    public int InterruptedGestureCount { get { lock (_gate) { return _interruptedGestures; } } }

    public PressedButtons Pressed { get { lock (_gate) { return _buttons.Current; } } }

    /// <summary>Zuletzt aufgezeichnetes Ereignis, ohne die ganze Aufnahme zu kopieren.</summary>
    public InputEvent? LastEvent { get { lock (_gate) { return _events.Count == 0 ? null : _events[^1]; } } }

    private bool _isRecording;
    private bool _capacityReached;
    private int _discardedInconsistent;
    private int _interruptedGestures;

    /// <summary>
    /// Startet eine Aufnahme. Bisherige Ereignisse bleiben erhalten (mit <see cref="Clear"/> löschen).
    /// Der Tastenstatus beginnt leer: Ein Up für eine schon vor dem Start gedrückte Taste wird verworfen.
    /// </summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_isRecording)
            {
                return;
            }

            _buttons.Reset();
            _capacityReached = _events.Count >= Capacity;
            _isRecording = !_capacityReached;
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _isRecording = false;
        }
    }

    /// <summary>Löscht alle Ereignisse und Zähler. Eine laufende Aufnahme läuft weiter.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _events.Clear();
            _buttons.Reset();
            _capacityReached = false;
            _discardedInconsistent = 0;
            _interruptedGestures = 0;
        }
    }

    public bool RecordMove(MonotonicTimestamp timestamp, ScreenPoint position, InputOrigin origin, DeviceId? device = null)
    {
        lock (_gate)
        {
            return _isRecording && Append(InputEvent.Move(timestamp, position, _buttons.Current, origin, device));
        }
    }

    public bool RecordButtonDown(MonotonicTimestamp timestamp, ScreenPoint position, MouseButton button, InputOrigin origin, DeviceId? device = null)
    {
        lock (_gate)
        {
            if (!_isRecording || !HasRoom())
            {
                return false;
            }

            if (!_buttons.TryPress(button, out var after))
            {
                _discardedInconsistent++;
                return false;
            }

            return Append(InputEvent.ButtonDown(timestamp, position, button, after, origin, device));
        }
    }

    public bool RecordButtonUp(MonotonicTimestamp timestamp, ScreenPoint position, MouseButton button, InputOrigin origin, DeviceId? device = null)
    {
        lock (_gate)
        {
            if (!_isRecording || !HasRoom())
            {
                return false;
            }

            if (!_buttons.TryRelease(button, out var after))
            {
                _discardedInconsistent++;
                return false;
            }

            return Append(InputEvent.ButtonUp(timestamp, position, button, after, origin, device));
        }
    }

    public bool RecordWheel(MonotonicTimestamp timestamp, ScreenPoint position, int delta, bool horizontal, InputOrigin origin, DeviceId? device = null)
    {
        if (delta == 0)
        {
            return false;
        }

        lock (_gate)
        {
            return _isRecording && Append(InputEvent.Wheel(timestamp, position, delta, horizontal, _buttons.Current, origin, device));
        }
    }

    /// <summary>
    /// Meldet, dass laufende Gesten ohne Up enden (Capture-/Fokusverlust). Setzt den Tastenstatus zurück,
    /// damit spätere Ereignisse wieder konsistent aufgezeichnet werden. Ohne gedrückte Taste wirkungslos.
    /// </summary>
    public void InterruptGesture()
    {
        lock (_gate)
        {
            if (_isRecording && _buttons.AnyPressed)
            {
                _interruptedGestures++;
                _buttons.Reset();
            }
        }
    }

    public IReadOnlyList<InputEvent> Snapshot()
    {
        lock (_gate)
        {
            return _events.ToArray();
        }
    }

    private bool HasRoom()
    {
        if (_events.Count < Capacity)
        {
            return true;
        }

        _capacityReached = true;
        _isRecording = false;
        return false;
    }

    private bool Append(InputEvent inputEvent)
    {
        if (!HasRoom())
        {
            return false;
        }

        _events.Add(inputEvent);
        if (_events.Count == Capacity)
        {
            _capacityReached = true;
            _isRecording = false;
        }

        return true;
    }
}
