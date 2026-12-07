using System.Collections.ObjectModel;
using System.Globalization;
using MouseAssist.App.Infrastructure;
using MouseAssist.App.Input;
using MouseAssist.Core.Input;
using MouseAssist.Core.Recording;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Clicks;

namespace MouseAssist.App.ClickTasks;

/// <summary>Fläche, auf der das Ziel platziert wird (Layout-Einheiten = WPF-DIPs).</summary>
internal interface ITargetSurface
{
    double SurfaceWidth { get; }

    double SurfaceHeight { get; }

    /// <summary>Rechnet ein Quadrat in Flächenkoordinaten in physische Bildschirmpixel um.</summary>
    ScreenRect ToScreen(double left, double top, double size);
}

/// <summary>
/// Führt die Klickaufgaben (D04) durch. Ablauf und Auswertung liegen in <see cref="ClickBatterySession"/>;
/// dieses ViewModel platziert Ziele, leitet Ereignisse weiter und zeigt Fortschritt und Zusammenfassung.
/// </summary>
internal sealed class ClickTasksViewModel : ObservableObject, IMouseInputSink
{
    private const double SurfaceMargin = 16;

    /// <summary>Wartezeit nach dem letzten Klick, bevor das nächste Ziel erscheint (mindestens Doppelklickzeit).</summary>
    private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(800);

    private readonly TimeProvider _timeProvider;
    private readonly GestureThresholds _thresholds;
    private readonly InputRecorder _recorder = new();
    private ClickBatterySession? _session;
    private int _seed;

    private string _instruction = "Mit „Klickaufgaben starten“ beginnen. Zuerst kommen einige Übungsversuche.";
    private string _progressText = string.Empty;
    private bool _isTargetVisible;
    private double _targetLeft;
    private double _targetTop;
    private double _targetSize;
    private bool _isFolderTarget;

    public ClickTasksViewModel(TimeProvider timeProvider, GestureThresholds thresholds)
    {
        _timeProvider = timeProvider;
        _thresholds = thresholds;
        StartCommand = new RelayCommand(Start, () => !IsActive);
        PauseResumeCommand = new RelayCommand(PauseOrResume, () => IsActive);
        SkipCommand = new RelayCommand(Skip, () => _session?.State == ClickSessionState.Running);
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

    public ITargetSurface? Surface { get; set; }

    public RelayCommand StartCommand { get; }

    public RelayCommand PauseResumeCommand { get; }

    public RelayCommand SkipCommand { get; }

    public RelayCommand AbortCommand { get; }

    public string ThresholdsText { get; }

    public ObservableCollection<string> SummaryLines { get; } = [];

    public string PauseResumeLabel => _session?.State == ClickSessionState.Paused ? "_Fortsetzen" : "_Pause";

    public string Instruction { get => _instruction; private set => SetProperty(ref _instruction, value); }

    public string ProgressText { get => _progressText; private set => SetProperty(ref _progressText, value); }

    public bool IsTargetVisible { get => _isTargetVisible; private set => SetProperty(ref _isTargetVisible, value); }

    public double TargetLeft { get => _targetLeft; private set => SetProperty(ref _targetLeft, value); }

    public double TargetTop { get => _targetTop; private set => SetProperty(ref _targetTop, value); }

    public double TargetSize { get => _targetSize; private set => SetProperty(ref _targetSize, value); }

    public bool IsFolderTarget { get => _isFolderTarget; private set => SetProperty(ref _isFolderTarget, value); }

    private bool IsActive => _session?.State is ClickSessionState.Running or ClickSessionState.Paused;

    public void OnMove(ScreenPoint position) => Forward(_recorder.RecordMove(Now(), position, InputOrigin.Unknown));

    public void OnButtonDown(MouseButton button, ScreenPoint position) =>
        Forward(_recorder.RecordButtonDown(Now(), position, button, InputOrigin.Unknown));

    public void OnButtonUp(MouseButton button, ScreenPoint position) =>
        Forward(_recorder.RecordButtonUp(Now(), position, button, InputOrigin.Unknown));

    public void OnWheel(int delta, ScreenPoint position) =>
        Forward(_recorder.RecordWheel(Now(), position, delta, horizontal: false, InputOrigin.Unknown));

    public void OnCaptureLost() => _recorder.InterruptGesture();

    /// <summary>Regelmäßig aus dem UI-Thread aufrufen; schließt Versuche ab und zeigt das nächste Ziel.</summary>
    public void Tick()
    {
        if (_session is null || !_session.Tick(Now()))
        {
            return;
        }

        if (_session.State == ClickSessionState.Finished)
        {
            Finish("Alle Klickaufgaben abgeschlossen. Vielen Dank!");
        }
        else
        {
            ShowNextTarget();
        }
    }

    private MonotonicTimestamp Now() => MonotonicTimestamp.Now(_timeProvider);

    private void Forward(bool recorded)
    {
        if (recorded && _recorder.LastEvent is { } inputEvent)
        {
            _session?.Record(inputEvent);
        }
    }

    private void Start()
    {
        _seed = Environment.TickCount & int.MaxValue;
        var plan = ClickBatteryPlanner.Create(new ClickBatteryOptions(), _seed);
        _session = new ClickBatterySession(plan, _thresholds, SettleTime);
        SummaryLines.Clear();
        _recorder.Clear();
        _recorder.Start();
        _session.Start();
        ShowNextTarget();
        RefreshCommands();
    }

    private void PauseOrResume()
    {
        if (_session is null)
        {
            return;
        }

        if (_session.State == ClickSessionState.Running)
        {
            _session.Pause();
            _recorder.Stop();
            IsTargetVisible = false;
            Instruction = "Pause. Mit „Fortsetzen“ geht es weiter; der unterbrochene Versuch wird wiederholt.";
        }
        else if (_session.State == ClickSessionState.Paused)
        {
            _session.Resume();
            _recorder.Start();
            ShowNextTarget();
        }

        RefreshCommands();
    }

    private void Skip()
    {
        if (_session?.State != ClickSessionState.Running)
        {
            return;
        }

        _session.Skip(Now());
        if (_session.State == ClickSessionState.Finished)
        {
            Finish("Alle Klickaufgaben abgeschlossen. Vielen Dank!");
        }
        else
        {
            ShowNextTarget();
        }
    }

    private void Abort()
    {
        _session?.Abort();
        Finish("Klickaufgaben abgebrochen. Bisherige Ergebnisse:");
    }

    private void ShowNextTarget()
    {
        if (_session?.CurrentSpec is not { } spec || Surface is null)
        {
            return;
        }

        var size = spec.TargetSize;
        var angle = spec.AngleDegrees * Math.PI / 180;
        var left = Clamp((Surface.SurfaceWidth / 2) + (spec.Distance * Math.Cos(angle)) - (size / 2), Surface.SurfaceWidth - size);
        var top = Clamp((Surface.SurfaceHeight / 2) + (spec.Distance * Math.Sin(angle)) - (size / 2), Surface.SurfaceHeight - size);

        TargetLeft = left;
        TargetTop = top;
        TargetSize = size;
        IsFolderTarget = spec.Kind != ClickTaskKind.SingleClick;
        IsTargetVisible = true;
        Instruction = (spec.IsPractice ? "Übung: " : string.Empty) + ClickTaskTexts.Instruction(spec.Kind);
        ProgressText = string.Format(
            CultureInfo.CurrentCulture,
            "Versuch {0} von {1} · {2} · Plan-Seed {3}",
            spec.Index + 1,
            _session.TotalTrials,
            ClickTaskTexts.TaskName(spec.Kind),
            _seed);

        _session.BeginTrial(Surface.ToScreen(left, top, size), Now());
        RefreshCommands();
    }

    private static double Clamp(double value, double max) =>
        Math.Max(SurfaceMargin, Math.Min(value, Math.Max(SurfaceMargin, max - SurfaceMargin)));

    private void Finish(string message)
    {
        _recorder.Stop();
        IsTargetVisible = false;
        Instruction = message;
        SummaryLines.Clear();
        if (_session is not null)
        {
            ProgressText = string.Format(
                CultureInfo.CurrentCulture,
                "{0} von {1} Versuchen bearbeitet (inkl. Übung) · Plan-Seed {2}",
                _session.Results.Count,
                _session.TotalTrials,
                _seed);

            foreach (var summary in ClickBatterySummary.Create(_session.Results))
            {
                SummaryLines.Add(FormatSummary(summary));
            }
        }

        RefreshCommands();
    }

    private static string FormatSummary(ClickTaskSummary s)
    {
        var errors = s.ErrorCounts.Count == 0
            ? "keine Fehler"
            : string.Join(", ", s.ErrorCounts.OrderByDescending(e => e.Value).Select(e => $"{ClickTaskTexts.Outcome(e.Key)}: {e.Value}"));

        return string.Format(
            CultureInfo.CurrentCulture,
            "{0}: {1} von {2} erfolgreich (übersprungen: {3}) – {4}",
            ClickTaskTexts.TaskName(s.Kind),
            s.Successes,
            s.ValidTrials,
            s.SkippedTrials,
            errors);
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
