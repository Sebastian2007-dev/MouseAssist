using System.Collections.ObjectModel;
using System.Globalization;
using MouseAssist.App.Infrastructure;
using MouseAssist.App.Input;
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
}

/// <summary>Liefert die Ergebnisse einer Aufgabenbatterie für Auswertung und Export.</summary>
internal interface IReportSource
{
    /// <summary>Nach Abschluss oder Abbruch einer Sitzung.</summary>
    event EventHandler? ResultsChanged;

    /// <summary>Aktuelle bzw. letzte Sitzung; null, wenn noch keine gestartet wurde.</summary>
    SessionReport? CreateSessionReport();
}

/// <summary>
/// Gemeinsamer Ablauf aller Aufgabenbatterien: Start, Pause, Überspringen, Abbruch, Ereignisweiterleitung und
/// Zusammenfassung. Ablauf und Bewertung liegen in <see cref="TrialSession{TSpec, TLayout, TEvaluation}"/>;
/// abgeleitete Klassen platzieren nur die Ziele und stellen den Zustand dar.
/// </summary>
internal abstract class TrialRunnerViewModel<TSpec, TLayout, TEvaluation> : ObservableObject, ITrialRunner, IReportSource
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

    protected TrialRunnerViewModel(TimeProvider timeProvider, GestureThresholds thresholds, string startLabel)
    {
        _timeProvider = timeProvider;
        Thresholds = thresholds;
        StartLabel = startLabel;
        _instruction = $"Mit „{startLabel.Replace("_", string.Empty, StringComparison.Ordinal)}“ beginnen. Zuerst kommen einige Übungsversuche.";
        StartCommand = new RelayCommand(Start, () => !IsActive);
        PauseResumeCommand = new RelayCommand(PauseOrResume, () => IsActive);
        SkipCommand = new RelayCommand(Skip, () => Session?.State == TrialSessionState.Running && Session.HasActiveTrial);
        AbortCommand = new RelayCommand(Abort, () => IsActive);
        ThresholdsText = string.Format(
            CultureInfo.CurrentCulture,
            "Bewertet mit den aktuellen Windows-Einstellungen: Doppelklickzeit {0:F0} ms, Doppelklick-Bereich {1}×{2} px, Ziehen ab {3}×{4} px.",
            thresholds.DoubleClickTime.TotalMilliseconds,
            thresholds.DoubleClickWidth,
            thresholds.DoubleClickHeight,
            thresholds.DragWidth,
            thresholds.DragHeight);
    }

    public event EventHandler? ResultsChanged;

    public ITargetSurface? Surface { get; set; }

    public string StartLabel { get; }

    public RelayCommand StartCommand { get; }

    public RelayCommand PauseResumeCommand { get; }

    public RelayCommand SkipCommand { get; }

    public RelayCommand AbortCommand { get; }

    public string ThresholdsText { get; }

    public ObservableCollection<string> SummaryLines { get; } = [];

    public string PauseResumeLabel => Session?.State == TrialSessionState.Paused ? "_Fortsetzen" : "_Pause";

    public string Instruction { get => _instruction; protected set => SetProperty(ref _instruction, value); }

    public string ProgressText { get => _progressText; private set => SetProperty(ref _progressText, value); }

    protected GestureThresholds Thresholds { get; }

    protected TrialSession<TSpec, TLayout, TEvaluation>? Session { get; private set; }

    private bool IsActive => Session?.State is TrialSessionState.Running or TrialSessionState.Paused;

    public SessionReport? CreateSessionReport() =>
        Session is null ? null : new SessionReport(TaskGroup, _seed, Session.State.ToString(), Session.TotalTrials, ToRows(Session.Results));

    public void OnMove(ScreenPoint position) => Forward(_recorder.RecordMove(Now(), position, InputOrigin.Unknown));

    public void OnButtonDown(MouseButton button, ScreenPoint position) =>
        Forward(_recorder.RecordButtonDown(Now(), position, button, InputOrigin.Unknown));

    public void OnButtonUp(MouseButton button, ScreenPoint position) =>
        Forward(_recorder.RecordButtonUp(Now(), position, button, InputOrigin.Unknown));

    public void OnWheel(int delta, ScreenPoint position) =>
        Forward(_recorder.RecordWheel(Now(), position, delta, horizontal: false, InputOrigin.Unknown));

    public void OnCaptureLost() => _recorder.InterruptGesture();

    public void Tick()
    {
        if (Session is null)
        {
            return;
        }

        var now = Now();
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
        Session = CreateSession(_seed);
        SummaryLines.Clear();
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

        var layout = PresentTrial(spec, Surface);
        Instruction = (spec.IsPractice ? "Übung: " : string.Empty) + InstructionFor(spec);
        ProgressText = string.Format(
            CultureInfo.CurrentCulture,
            "Versuch {0} von {1} · {2} · Plan-Seed {3}",
            spec.Index + 1,
            Session.TotalTrials,
            TaskNameFor(spec),
            _seed);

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

    private void RefreshCommands()
    {
        OnPropertyChanged(nameof(PauseResumeLabel));
        StartCommand.RaiseCanExecuteChanged();
        PauseResumeCommand.RaiseCanExecuteChanged();
        SkipCommand.RaiseCanExecuteChanged();
        AbortCommand.RaiseCanExecuteChanged();
    }
}
