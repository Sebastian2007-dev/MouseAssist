using MouseAssist.Core.Input;
using MouseAssist.Core.Time;

namespace MouseAssist.Diagnostics.Clicks;

public enum ClickSessionState
{
    NotStarted,
    Running,
    Paused,
    Finished,
    Aborted,
}

/// <summary>Ergebnis eines Versuchs. Übersprungene Versuche haben keine Auswertung und zählen als Abbruch.</summary>
public sealed record ClickTrialRecord(
    ClickTrialSpec Spec,
    ScreenRect Target,
    MonotonicTimestamp StartTime,
    MonotonicTimestamp EndTime,
    IReadOnlyList<InputEvent> Events,
    bool Skipped,
    ClickTrialEvaluation? Evaluation);

/// <summary>
/// Ablauf der Klickaufgaben ohne UI-Abhängigkeit. Die Oberfläche platziert das Ziel, meldet es mit
/// <see cref="BeginTrial"/>, reicht Ereignisse über <see cref="Record"/> weiter und ruft regelmäßig <see cref="Tick"/> auf.
/// Pausen und Abbruch sind jederzeit möglich; ein unterbrochener Versuch wird verworfen und nach der Pause neu begonnen.
/// Nicht threadsicher (Aufrufe aus dem UI-Thread).
/// </summary>
public sealed class ClickBatterySession
{
    private readonly IReadOnlyList<ClickTrialSpec> _plan;
    private readonly List<ClickTrialRecord> _results = [];
    private readonly List<InputEvent> _currentEvents = [];
    private int _index;
    private ScreenRect _currentTarget;
    private MonotonicTimestamp _currentStart;

    /// <param name="settleTime">Wartezeit nach dem letzten Klick; mindestens die Doppelklickzeit.</param>
    public ClickBatterySession(IReadOnlyList<ClickTrialSpec> plan, GestureThresholds thresholds, TimeSpan settleTime)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(thresholds);
        _plan = plan;
        Thresholds = thresholds;
        SettleTime = settleTime > thresholds.DoubleClickTime ? settleTime : thresholds.DoubleClickTime;
    }

    public GestureThresholds Thresholds { get; }

    public TimeSpan SettleTime { get; }

    public ClickSessionState State { get; private set; } = ClickSessionState.NotStarted;

    public int TotalTrials => _plan.Count;

    /// <summary>Index des aktuellen Versuchs im Plan (0-basiert).</summary>
    public int CurrentIndex => _index;

    /// <summary>Aktueller Versuch, solange die Sitzung läuft oder pausiert ist.</summary>
    public ClickTrialSpec? CurrentSpec =>
        State is ClickSessionState.Running or ClickSessionState.Paused && _index < _plan.Count ? _plan[_index] : null;

    /// <summary>Ziel ist platziert und Ereignisse werden dem Versuch zugeordnet.</summary>
    public bool HasActiveTrial { get; private set; }

    public IReadOnlyList<ClickTrialRecord> Results => _results;

    public void Start()
    {
        RequireState(ClickSessionState.NotStarted);
        State = _plan.Count == 0 ? ClickSessionState.Finished : ClickSessionState.Running;
    }

    public void BeginTrial(ScreenRect target, MonotonicTimestamp now)
    {
        RequireState(ClickSessionState.Running);
        if (HasActiveTrial)
        {
            throw new InvalidOperationException("Es läuft bereits ein Versuch.");
        }

        _currentTarget = target;
        _currentStart = now;
        _currentEvents.Clear();
        HasActiveTrial = true;
    }

    /// <summary>Ordnet ein Ereignis dem aktiven Versuch zu; sonst wird es ignoriert.</summary>
    public void Record(InputEvent inputEvent)
    {
        if (State == ClickSessionState.Running && HasActiveTrial)
        {
            _currentEvents.Add(inputEvent);
        }
    }

    /// <returns>true, wenn der aktive Versuch dadurch abgeschlossen wurde.</returns>
    public bool Tick(MonotonicTimestamp now)
    {
        if (State != ClickSessionState.Running || !HasActiveTrial)
        {
            return false;
        }

        var spec = _plan[_index];
        if (!ClickTrialCompletion.IsComplete(spec.Kind, _currentEvents, now, Thresholds, SettleTime))
        {
            return false;
        }

        var events = _currentEvents.ToArray();
        var evaluation = ClickTrialEvaluator.Evaluate(spec.Kind, _currentTarget, events, Thresholds);
        Complete(new ClickTrialRecord(spec, _currentTarget, _currentStart, now, events, Skipped: false, evaluation));
        return true;
    }

    /// <summary>Überspringt den aktuellen Versuch (z. B. auf Wunsch der Testperson).</summary>
    public void Skip(MonotonicTimestamp now)
    {
        RequireState(ClickSessionState.Running);
        var target = HasActiveTrial ? _currentTarget : default;
        var start = HasActiveTrial ? _currentStart : now;
        Complete(new ClickTrialRecord(_plan[_index], target, start, now, _currentEvents.ToArray(), Skipped: true, Evaluation: null));
    }

    public void Pause()
    {
        RequireState(ClickSessionState.Running);
        DiscardActiveTrial();
        State = ClickSessionState.Paused;
    }

    public void Resume()
    {
        RequireState(ClickSessionState.Paused);
        State = ClickSessionState.Running;
    }

    /// <summary>Beendet die Sitzung; abgeschlossene Versuche bleiben erhalten.</summary>
    public void Abort()
    {
        if (State is ClickSessionState.Finished or ClickSessionState.Aborted)
        {
            return;
        }

        DiscardActiveTrial();
        State = ClickSessionState.Aborted;
    }

    private void Complete(ClickTrialRecord record)
    {
        _results.Add(record);
        DiscardActiveTrial();
        _index++;
        if (_index >= _plan.Count)
        {
            State = ClickSessionState.Finished;
        }
    }

    private void DiscardActiveTrial()
    {
        HasActiveTrial = false;
        _currentEvents.Clear();
    }

    private void RequireState(ClickSessionState expected)
    {
        if (State != expected)
        {
            throw new InvalidOperationException($"Erwartet Zustand {expected}, aktuell {State}.");
        }
    }
}
