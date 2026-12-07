using System.Collections.ObjectModel;
using System.Globalization;
using MouseAssist.App.Infrastructure;
using MouseAssist.App.Input;
using MouseAssist.Core.Assist;
using MouseAssist.Core.Input;
using MouseAssist.Core.Recording;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Diagnostics.Trials;

namespace MouseAssist.App.Trials;

/// <summary>Nicht-generische Sicht auf einen Aufgabenablauf für die View.</summary>
internal interface ITrialRunner : IMouseInputSink
{
    ITargetSurface? Surface { get; set; }

    /// <summary>Regelmäßig aus dem UI-Thread aufrufen.</summary>
    void Tick();

    /// <summary>Startet beim nächsten <see cref="Tick"/>, sobald die Fläche Platz hat (geführter Ablauf).</summary>
    void RequestStart();

    /// <summary>Sitzung läuft oder ist pausiert.</summary>
    bool IsActive { get; }
}

/// <summary>Liefert die Ergebnisse einer Aufgabenbatterie für Auswertung und Export.</summary>
internal interface IReportSource
{
    /// <summary>Nach Abschluss oder Abbruch einer Sitzung.</summary>
    event EventHandler? ResultsChanged;

    /// <summary>Aktuelle bzw. letzte Sitzung; null, wenn noch keine gestartet wurde.</summary>
    SessionReport? CreateSessionReport();
}

/// <summary>Ein Test aus Sicht des Ablaufs: steuerbar und auswertbar.</summary>
internal interface ITestRunner : ITrialRunner, IReportSource
{
    /// <summary>Windows-Schwellen, mit denen die letzte Sitzung bewertet wurde.</summary>
    GestureThresholds Thresholds { get; }

    /// <summary>Ergebnisse verwerfen (Zurücksetzen); nur außerhalb einer laufenden Sitzung.</summary>
    void ClearResults();

    /// <summary>Letzte Sitzung so nachgerechnet, als wäre <paramref name="profile"/> aktiv gewesen (A11).</summary>
    SessionReport? PredictSessionReport(AssistProfile profile);
}

/// <summary>
/// Gemeinsamer Ablauf aller Aufgabenbatterien: Start, Pause, Überspringen, Abbruch, Ereignisweiterleitung und
/// Zusammenfassung. Ablauf und Bewertung liegen in <see cref="TrialSession{TSpec, TLayout, TEvaluation}"/>;
/// abgeleitete Klassen platzieren nur die Ziele und stellen den Zustand dar.
/// </summary>
internal abstract class TrialRunnerViewModel<TSpec, TLayout, TEvaluation> : ObservableObject, ITestRunner
    where TSpec : class, ITrialSpec
    where TEvaluation : class
{
    /// <summary>Wartezeit nach dem letzten Klick, bevor die nächste Aufgabe erscheint (mindestens Doppelklickzeit).</summary>
    protected static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(800);

    protected const double SurfaceMargin = 16;

    private readonly TimeProvider _timeProvider;
    private readonly InputRecorder _recorder = new();
    private int _seed;
    private string _instruction;
    private string _progressText = string.Empty;
    private double _progress;
    private string _phaseText = string.Empty;
    private string _feedback = string.Empty;
    private string _taskName = string.Empty;
    private bool _startRequested;
    private MonotonicTimestamp? _presentAt;
    private readonly Func<GestureThresholds> _readThresholds;
    private GestureThresholds _thresholds;
    private string _thresholdsText = string.Empty;

    /// <param name="readThresholds">Liest die aktuellen Windows-Schwellen; wird bei jedem Start aufgerufen.</param>
    protected TrialRunnerViewModel(TimeProvider timeProvider, Func<GestureThresholds> readThresholds, string startLabel)
    {
        ArgumentNullException.ThrowIfNull(readThresholds);
        _timeProvider = timeProvider;
        _readThresholds = readThresholds;
        _thresholds = readThresholds();
        StartLabel = startLabel;
        _instruction = $"Mit „{startLabel.Replace("_", string.Empty, StringComparison.Ordinal)}“ beginnen. Zuerst kommen einige Übungsversuche.";
        StartCommand = new RelayCommand(Start, () => !IsActive);
        PauseResumeCommand = new RelayCommand(PauseOrResume, () => IsActive);
        SkipCommand = new RelayCommand(Skip, () => Session?.State == TrialSessionState.Running && Session.HasActiveTrial);
        AbortCommand = new RelayCommand(Abort, () => IsActive);
        UpdateThresholdsText();
    }

    public event EventHandler? ResultsChanged;

    public ITargetSurface? Surface { get; set; }

    public string StartLabel { get; }

    public RelayCommand StartCommand { get; }

    public RelayCommand PauseResumeCommand { get; }

    public RelayCommand SkipCommand { get; }

    public RelayCommand AbortCommand { get; }

    public string ThresholdsText { get => _thresholdsText; private set => SetProperty(ref _thresholdsText, value); }

    public ObservableCollection<string> SummaryLines { get; } = [];

    public string PauseResumeLabel => Session?.State == TrialSessionState.Paused ? "_Fortsetzen" : "_Pause";

    public string Instruction { get => _instruction; protected set => SetProperty(ref _instruction, value); }

    public string ProgressText { get => _progressText; private set => SetProperty(ref _progressText, value); }

    /// <summary>Anteil bearbeiteter Versuche (0–1).</summary>
    public double Progress { get => _progress; private set => SetProperty(ref _progress, value); }

    /// <summary>Name der aktuellen Teilaufgabe, z. B. „Doppelklick“.</summary>
    public string TaskName { get => _taskName; private set => SetProperty(ref _taskName, value); }

    /// <summary>„Übung“ oder „Wertung“.</summary>
    public string PhaseText { get => _phaseText; private set => SetProperty(ref _phaseText, value); }

    /// <summary>Kurze Rückmeldung zum letzten Versuch (optional, z. B. beim Zielen).</summary>
    public string Feedback { get => _feedback; protected set => SetProperty(ref _feedback, value); }

    public bool IsActive => Session?.State is TrialSessionState.Running or TrialSessionState.Paused;

    public GestureThresholds Thresholds => _thresholds;

    protected TrialSession<TSpec, TLayout, TEvaluation>? Session { get; private set; }

    /// <summary>Letzte bekannte Zeigerposition auf der Fläche (auch außerhalb eines Versuchs).</summary>
    protected ScreenPoint? LastPointerPosition { get; private set; }

    public SessionReport? PredictSessionReport(AssistProfile profile) =>
        Session is null ? null : new SessionReport(TaskGroup, _seed, Session.State.ToString(), Session.TotalTrials,
            ToRows(TrialReplay.Reevaluate(Session.Results, Session.Protocol, events => AssistReplay.Run(events, profile))));

    public void ClearResults()
    {
        if (IsActive)
        {
            return;
        }

        Session = null;
        SummaryLines.Clear();
        Feedback = string.Empty;
    }

    public SessionReport? CreateSessionReport() =>
        Session is null ? null : new SessionReport(TaskGroup, _seed, Session.State.ToString(), Session.TotalTrials, ToRows(Session.Results));

    public void OnMove(ScreenPoint position)
    {
        LastPointerPosition = position;
        Forward(_recorder.RecordMove(Now(), position, InputOrigin.Unknown));
    }

    public void OnButtonDown(MouseButton button, ScreenPoint position)
    {
        LastPointerPosition = position;
        Forward(_recorder.RecordButtonDown(Now(), position, button, InputOrigin.Unknown));
    }

    public void OnButtonUp(MouseButton button, ScreenPoint position)
    {
        LastPointerPosition = position;
        Forward(_recorder.RecordButtonUp(Now(), position, button, InputOrigin.Unknown));
    }

    public void RequestStart() => _startRequested = true;

    public void OnWheel(int delta, ScreenPoint position) =>
        Forward(_recorder.RecordWheel(Now(), position, delta, horizontal: false, InputOrigin.Unknown));

    public void OnCaptureLost() => _recorder.InterruptGesture();

    public void Tick()
    {
        if (_startRequested && Surface is { SurfaceWidth: > 0 })
        {
            _startRequested = false;
            Start();
        }

        if (Session is null)
        {
            return;
        }

        var now = Now();
        if (_presentAt is { } due && now >= due && Session.State == TrialSessionState.Running)
        {
            _presentAt = null;
            PresentNow();
            return;
        }

        if (!Session.Tick(now))
        {
            if (Session.HasActiveTrial)
            {
                UpdateLiveView(Session.CurrentSpec!, Session.CurrentLayout, Session.CurrentEvents, now);
            }

            return;
        }

        AdvanceOrFinish();
    }

    /// <summary>Stabiler Gruppenname im Export („clicks“, „drag“, „explorer“).</summary>
    protected abstract string TaskGroup { get; }

    protected abstract TrialSession<TSpec, TLayout, TEvaluation> CreateSession(int seed);

    protected abstract IReadOnlyList<TrialResultRow> ToRows(IReadOnlyList<TrialRecord<TSpec, TLayout, TEvaluation>> results);

    /// <summary>Zeigt die Aufgabe an und liefert ihre Platzierung in Bildschirmpixeln.</summary>
    protected abstract TLayout PresentTrial(TSpec spec, ITargetSurface surface);

    protected abstract void HideTrial();

    protected abstract string InstructionFor(TSpec spec);

    protected abstract string TaskNameFor(TSpec spec);

    protected abstract IEnumerable<string> SummarizeResults(IReadOnlyList<TrialRecord<TSpec, TLayout, TEvaluation>> results);

    /// <summary>Wartezeit, bevor ein Versuch erscheint (z. B. zufällige Vorperiode beim Zielen).</summary>
    protected virtual TimeSpan PresentationDelay(TSpec spec) => TimeSpan.Zero;

    /// <summary>Nach jedem abgeschlossenen (nicht übersprungenen) Versuch.</summary>
    protected virtual void OnTrialCompleted(TrialRecord<TSpec, TLayout, TEvaluation> record)
    {
    }

    /// <summary>Optionale Live-Darstellung (z. B. mitgezogenes Objekt) nach jedem Ereignis und Tick.</summary>
    protected virtual void UpdateLiveView(TSpec spec, TLayout layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now)
    {
    }

    /// <summary>Platziert ein Element um den Flächenmittelpunkt plus Versatz, begrenzt auf die Fläche.</summary>
    protected static double PlaceCentered(double surfaceExtent, double offset, double size) =>
        Math.Max(SurfaceMargin, Math.Min((surfaceExtent / 2) + offset - (size / 2), Math.Max(SurfaceMargin, surfaceExtent - size - SurfaceMargin)));

    protected static string FormatSummary<TKey, TOutcome>(TaskSummary<TKey, TOutcome> s, Func<TKey, string> taskName, Func<TOutcome, string> outcomeText)
        where TOutcome : notnull
    {
        var errors = s.ErrorCounts.Count == 0
            ? "keine Fehler"
            : string.Join(", ", s.ErrorCounts.OrderByDescending(e => e.Value).Select(e => $"{outcomeText(e.Key)}: {e.Value}"));

        return string.Format(
            CultureInfo.CurrentCulture,
            "{0}: {1} von {2} erfolgreich (übersprungen: {3}) – {4}",
            taskName(s.Key),
            s.Successes,
            s.ValidTrials,
            s.SkippedTrials,
            errors);
    }

    protected MonotonicTimestamp Now() => MonotonicTimestamp.Now(_timeProvider);

    private void Forward(bool recorded)
    {
        if (!recorded || _recorder.LastEvent is not { } inputEvent || Session is null)
        {
            return;
        }

        Session.Record(inputEvent);
        if (Session.HasActiveTrial)
        {
            UpdateLiveView(Session.CurrentSpec!, Session.CurrentLayout, Session.CurrentEvents, inputEvent.Timestamp);
        }
    }

    private void Start()
    {
        _seed = Environment.TickCount & int.MaxValue;
        _thresholds = _readThresholds();
        UpdateThresholdsText();
        Session = CreateSession(_seed);
        SummaryLines.Clear();
        Feedback = string.Empty;
        _presentAt = null;
        _recorder.Clear();
        _recorder.Start();
        Session.Start();
        AdvanceOrFinish();
    }

    private void PauseOrResume()
    {
        if (Session?.State == TrialSessionState.Running)
        {
            Session.Pause();
            _presentAt = null;
            _recorder.Stop();
            HideTrial();
            Instruction = "Pause. Mit „Fortsetzen“ geht es weiter; der unterbrochene Versuch wird wiederholt.";
        }
        else if (Session?.State == TrialSessionState.Paused)
        {
            Session.Resume();
            _recorder.Start();
            ShowCurrentTrial();
        }

        RefreshCommands();
    }

    private void Skip()
    {
        if (Session is { State: TrialSessionState.Running, HasActiveTrial: true })
        {
            Session.Skip(Now());
            AdvanceOrFinish();
        }
    }

    private void Abort()
    {
        _presentAt = null;
        Session?.Abort();
        Finish("Abgebrochen. Bisherige Ergebnisse:");
    }

    private void AdvanceOrFinish()
    {
        if (Session?.State == TrialSessionState.Finished)
        {
            Finish("Alle Aufgaben abgeschlossen. Vielen Dank!");
        }
        else
        {
            ShowCurrentTrial();
        }
    }

    private void ShowCurrentTrial()
    {
        if (Session?.CurrentSpec is not { } spec || Surface is null)
        {
            return;
        }

        Instruction = InstructionFor(spec);
        PhaseText = spec.IsPractice ? "Übung" : "Wertung";
        TaskName = TaskNameFor(spec);
        Progress = Session.TotalTrials == 0 ? 0 : (double)spec.Index / Session.TotalTrials;
        ProgressText = string.Format(CultureInfo.CurrentCulture, "Versuch {0} von {1}", spec.Index + 1, Session.TotalTrials);
        RefreshCommands();

        var delay = PresentationDelay(spec);
        if (delay > TimeSpan.Zero)
        {
            HideTrial();
            _presentAt = Now() + delay;
            return;
        }

        PresentNow();
    }

    private void PresentNow()
    {
        if (Session?.CurrentSpec is not { } spec || Surface is null)
        {
            return;
        }

        Feedback = string.Empty;
        var layout = PresentTrial(spec, Surface);
        Session.BeginTrial(layout, Now());
        RefreshCommands();
    }

    private void Finish(string message)
    {
        _recorder.Stop();
        HideTrial();
        Instruction = message;
        SummaryLines.Clear();
        if (Session is not null)
        {
            Progress = 1;
            PhaseText = string.Empty;
            ProgressText = string.Format(
                CultureInfo.CurrentCulture,
                "{0} von {1} Versuchen bearbeitet (inkl. Übung) · Plan-Seed {2}",
                Session.Results.Count,
                Session.TotalTrials,
                _seed);

            foreach (var line in SummarizeResults(Session.Results))
            {
                SummaryLines.Add(line);
            }
        }

        RefreshCommands();
        ResultsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateThresholdsText() => ThresholdsText = string.Format(
        CultureInfo.CurrentCulture,
        "Bewertet mit den aktuellen Windows-Einstellungen: Doppelklickzeit {0:F0} ms, Doppelklick-Bereich {1}×{2} px, Ziehen ab {3}×{4} px.",
        _thresholds.DoubleClickTime.TotalMilliseconds,
        _thresholds.DoubleClickWidth,
        _thresholds.DoubleClickHeight,
        _thresholds.DragWidth,
        _thresholds.DragHeight);

    private void RefreshCommands()
    {
        OnPropertyChanged(nameof(PauseResumeLabel));
        StartCommand.RaiseCanExecuteChanged();
        PauseResumeCommand.RaiseCanExecuteChanged();
        SkipCommand.RaiseCanExecuteChanged();
        AbortCommand.RaiseCanExecuteChanged();
    }
}
