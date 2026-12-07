using MouseAssist.Core.Gestures;
using MouseAssist.Core.Input;
using MouseAssist.Core.Time;

namespace MouseAssist.Core.Assist;

/// <summary>
/// Verbindet Hook-Meldungen (Taste/Position/Millisekundenzeit) mit dem <see cref="GestureStateMachine"/> (A03).
/// Führt den Tastenstatus konsistent nach (widersprüchliche Meldungen erreichen den Automaten nicht), rechnet die
/// 32-Bit-Hookzeit in monotone Zeit um und übernimmt neue Optionen nur im Leerlauf. Ein Aufrufer (Hook-Thread);
/// <see cref="Request"/> darf von jedem Thread kommen.
/// </summary>
public sealed class ClickStabilizer
{
    private readonly GestureStateMachine _machine = new(ClickStabilizationOptions.Off);
    private readonly ButtonStateTracker _buttons = new();
    private ClickStabilizationOptions? _requested;
    private uint? _lastTime;
    private long _elapsedMs;

    public GestureState State => _machine.State;

    public ClickStabilizationOptions Options => _machine.Options;

    public PressedButtons Pressed => _buttons.Current;

    public long SuppressedMoves => _machine.SuppressedMoves;

    /// <summary>Neue Optionen; gelten ab dem nächsten Leerlauf, nie mitten in einer Geste.</summary>
    public void Request(ClickStabilizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        Volatile.Write(ref _requested, options);
    }

    /// <summary>Fail-open/Pause: sofort nichts mehr zurückhalten. Der Tastenstatus wird weiter geführt.</summary>
    public void Reset() => _machine.Reset();

    public void Button(MouseButton button, bool down, int x, int y, uint timeMs)
    {
        Apply();
        var time = Stamp(timeMs);
        var position = new ScreenPoint(x, y);
        if (down)
        {
            if (_buttons.TryPress(button, out var after))
            {
                _machine.Process(InputEvent.ButtonDown(time, position, button, after));
            }
        }
        else if (_buttons.TryRelease(button, out var after))
        {
            _machine.Process(InputEvent.ButtonUp(time, position, button, after));
        }
    }

    /// <param name="x">Vom Hook gemeldete Zielposition (Zeiger + Bewegung).</param>
    /// <returns>true = Bewegung verwerfen, der Zeiger bleibt stehen.</returns>
    public bool ShouldSuppressMove(int x, int y, uint timeMs)
    {
        Apply();
        var time = Stamp(timeMs);
        return _machine.Process(InputEvent.Move(time, new ScreenPoint(x, y), _buttons.Current)) == GestureDecision.SuppressMove;
    }

    private void Apply()
    {
        if (Interlocked.Exchange(ref _requested, null) is { } next)
        {
            _machine.Configure(next);
        }
    }

    private MonotonicTimestamp Stamp(uint timeMs)
    {
        if (_lastTime is { } last)
        {
            // Überlauf nach 49 Tagen über die Differenz; Rücksprünge zählen als 0.
            var delta = unchecked((int)(timeMs - last));
            _elapsedMs += Math.Max(0, delta);
        }

        _lastTime = timeMs;
        return MonotonicTimestamp.FromTimeSpan(TimeSpan.FromMilliseconds(_elapsedMs));
    }
}
