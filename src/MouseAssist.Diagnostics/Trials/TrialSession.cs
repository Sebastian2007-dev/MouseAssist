using MouseAssist.Core.Input;
using MouseAssist.Core.Time;

namespace MouseAssist.Diagnostics.Trials;

public enum TrialSessionState
{
    NotStarted,
    Running,
    Paused,
    Finished,
    Aborted,
}

/// <summary>Ergebnis eines Versuchs. Übersprungene Versuche haben keine Bewertung und zählen als Abbruch.</summary>
public sealed record TrialRecord<TSpec, TLayout, TEvaluation>(
    TSpec Spec,
    TLayout Layout,
    MonotonicTimestamp StartTime,
    MonotonicTimestamp EndTime,
    IReadOnlyList<InputEvent> Events,
    bool Skipped,
    TEvaluation? Evaluation)
    where TEvaluation : class;

/// <summary>
/// Ablauf einer Aufgabenbatterie ohne UI-Abhängigkeit. Die Oberfläche platziert die Ziele, meldet sie mit
/// <see cref="BeginTrial"/>, reicht Ereignisse über <see cref="Record"/> weiter und ruft regelmäßig <see cref="Tick"/> auf.
/// Keine erzwungene Geschwindigkeit; Pause, Überspringen und Abbruch jederzeit. Ein durch Pause unterbrochener
/// Versuch wird verworfen und danach wiederholt. Nicht threadsicher (Aufrufe aus dem UI-Thread).
/// </summary>
public sealed class TrialSession<TSpec, TLayout, TEvaluation>
    where TSpec : class, ITrialSpec
    where TEvaluation : class
{
    private readonly IReadOnlyList<TSpec> _plan;
    private readonly List<TrialRecord<TSpec, TLayout, TEvaluation>> _results = [];
    private readonly List<InputEvent> _currentEvents = [];
    private TLayout _currentLayout = default!;
    private MonotonicTimestamp _currentStart;

    public TrialSession(IReadOnlyList<TSpec> plan, ITrialProtocol<TSpec, TLayout, TEvaluation> protocol)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(protocol);
        _plan = plan;
        Protocol = protocol;
    }

    public ITrialProtocol<TSpec, TLayout, TEvaluation> Protocol { get; }

    public TrialSessionState State { get; private set; } = TrialSessionState.NotStarted;

    public int TotalTrials => _plan.Count;

    /// <summary>Index des aktuellen Versuchs im Plan.</summary>
    public int CurrentIndex { get; private set; }

    /// <summary>Aktueller Versuch, solange die Sitzung läuft oder pausiert ist.</summary>
    public TSpec? CurrentSpec =>
        State is TrialSessionState.Running or TrialSessionState.Paused && CurrentIndex < _plan.Count ? _plan[CurrentIndex] : null;

    /// <summary>Ziele sind platziert und Ereignisse werden dem Versuch zugeordnet.</summary>
    public bool HasActiveTrial { get; private set; }

    public TLayout CurrentLayout =>
        HasActiveTrial ? _currentLayout : throw new InvalidOperationException("Kein aktiver Versuch.");

    /// <summary>Ereignisse des aktiven Versuchs (z. B. für Live-Darstellung).</summary>
    public IReadOnlyList<InputEvent> CurrentEvents => _currentEvents;

    public IReadOnlyList<TrialRecord<TSpec, TLayout, TEvaluation>> Results => _results;

    public void Start()
    {
        RequireState(TrialSessionState.NotStarted);
        State = _plan.Count == 0 ? TrialSessionState.Finished : TrialSessionState.Running;
    }

    public void BeginTrial(TLayout layout, MonotonicTimestamp now)
    {
        RequireState(TrialSessionState.Running);
        if (HasActiveTrial)
        {
            throw new InvalidOperationException("Es läuft bereits ein Versuch.");
        }

        _currentLayout = layout;
        _currentStart = now;
        _currentEvents.Clear();
        HasActiveTrial = true;
    }

    /// <summary>Ordnet ein Ereignis dem aktiven Versuch zu; ohne aktiven Versuch wird es ignoriert.</summary>
    public void Record(InputEvent inputEvent)
    {
        if (State == TrialSessionState.Running && HasActiveTrial)
        {
            _currentEvents.Add(inputEvent);
        }
    }

    /// <returns>true, wenn der aktive Versuch dadurch abgeschlossen wurde.</returns>
    public bool Tick(MonotonicTimestamp now)
    {
        if (State != TrialSessionState.Running || !HasActiveTrial)
        {
            return false;
        }

        var spec = _plan[CurrentIndex];
        if (!Protocol.IsComplete(spec, _currentLayout, _currentEvents, now))
        {
            return false;
        }

        var events = _currentEvents.ToArray();
        var evaluation = Protocol.Evaluate(spec, _currentLayout, events, now);
        Complete(new(spec, _currentLayout, _currentStart, now, events, Skipped: false, evaluation));
        return true;
    }

    /// <summary>Überspringt den aktiven Versuch (z. B. auf Wunsch der Testperson).</summary>
    public void Skip(MonotonicTimestamp now)
    {
        RequireState(TrialSessionState.Running);
        if (!HasActiveTrial)
        {
            throw new InvalidOperationException("Kein aktiver Versuch.");
        }

        Complete(new(_plan[CurrentIndex], _currentLayout, _currentStart, now, _currentEvents.ToArray(), Skipped: true, Evaluation: null));
    }

    public void Pause()
    {
        RequireState(TrialSessionState.Running);
        DiscardActiveTrial();
        State = TrialSessionState.Paused;
    }

    public void Resume()
    {
        RequireState(TrialSessionState.Paused);
        State = TrialSessionState.Running;
    }

    /// <summary>Beendet die Sitzung; abgeschlossene Versuche bleiben erhalten.</summary>
    public void Abort()
    {
        if (State is TrialSessionState.Finished or TrialSessionState.Aborted)
        {
            return;
        }

        DiscardActiveTrial();
        State = TrialSessionState.Aborted;
    }

    private void Complete(TrialRecord<TSpec, TLayout, TEvaluation> record)
    {
        _results.Add(record);
        DiscardActiveTrial();
        CurrentIndex++;
        if (CurrentIndex >= _plan.Count)
        {
            State = TrialSessionState.Finished;
        }
    }

    private void DiscardActiveTrial()
    {
        HasActiveTrial = false;
        _currentEvents.Clear();
        _currentLayout = default!;
    }

    private void RequireState(TrialSessionState expected)
    {
        if (State != expected)
        {
            throw new InvalidOperationException($"Erwartet Zustand {expected}, aktuell {State}.");
        }
    }
}
