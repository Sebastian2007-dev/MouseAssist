using MouseAssist.App.Trials;
using MouseAssist.Core.Input;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Clicks;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Diagnostics.Trials;

namespace MouseAssist.App.ClickTasks;

/// <summary>Klickaufgaben (D04): Kreis (Einzelklick), Ordner (Doppelklick) oder Blatt mit zwei Punkten (getrennte Klicks).</summary>
internal sealed class ClickTasksViewModel(TimeProvider timeProvider, Func<GestureThresholds> thresholds)
    : TrialRunnerViewModel<ClickTrialSpec, ScreenRect, ClickTrialEvaluation>(timeProvider, thresholds, "Klickaufgaben _starten")
{
    private bool _isTargetVisible;
    private double _targetLeft;
    private double _targetTop;
    private double _targetSize;
    private ClickTaskKind _kind;
    private bool _isTargetDone;

    public bool IsTargetVisible { get => _isTargetVisible; private set => SetProperty(ref _isTargetVisible, value); }

    public double TargetLeft { get => _targetLeft; private set => SetProperty(ref _targetLeft, value); }

    public double TargetTop { get => _targetTop; private set => SetProperty(ref _targetTop, value); }

    public double TargetSize { get => _targetSize; private set => SetProperty(ref _targetSize, value); }

    /// <summary>Teilaufgabe des aktuellen Ziels; bestimmt die Form, damit getrennte Klicks nicht wie ein Doppelklick-Ordner aussehen.</summary>
    public ClickTaskKind Kind
    {
        get => _kind;
        private set
        {
            if (SetProperty(ref _kind, value))
            {
                OnPropertyChanged(nameof(IsCircleTarget));
                OnPropertyChanged(nameof(IsFolderTarget));
                OnPropertyChanged(nameof(IsSeparateTarget));
            }
        }
    }

    public bool IsCircleTarget => _kind == ClickTaskKind.SingleClick;

    public bool IsFolderTarget => _kind == ClickTaskKind.DoubleClick;

    public bool IsSeparateTarget => _kind == ClickTaskKind.SeparateClicks;

    /// <summary>Erwartete Klicks sind erfolgt; der Versuch wartet nur noch kurz auf mögliche weitere Klicks.</summary>
    public bool IsTargetDone { get => _isTargetDone; private set => SetProperty(ref _isTargetDone, value); }

    protected override string TaskGroup => "clicks";

    protected override IReadOnlyList<TrialResultRow> ToRows(IReadOnlyList<TrialRecord<ClickTrialSpec, ScreenRect, ClickTrialEvaluation>> results) =>
        TrialRows.FromClicks(results);

    protected override TrialSession<ClickTrialSpec, ScreenRect, ClickTrialEvaluation> CreateSession(int seed) =>
        new(ClickBatteryPlanner.Create(new ClickBatteryOptions(), seed), new ClickTrialProtocol(Thresholds, SettleTime));

    protected override ScreenRect PresentTrial(ClickTrialSpec spec, ITargetSurface surface)
    {
        var angle = spec.AngleDegrees * Math.PI / 180;
        TargetSize = spec.TargetSize;
        TargetLeft = PlaceCentered(surface.SurfaceWidth, spec.Distance * Math.Cos(angle), spec.TargetSize);
        TargetTop = PlaceCentered(surface.SurfaceHeight, spec.Distance * Math.Sin(angle), spec.TargetSize);
        Kind = spec.Kind;
        IsTargetDone = false;
        IsTargetVisible = true;
        return surface.ToScreen(TargetLeft, TargetTop, TargetSize, TargetSize);
    }

    protected override void HideTrial() => IsTargetVisible = false;

    protected override void UpdateLiveView(ClickTrialSpec spec, ScreenRect layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now)
    {
        if (IsTargetDone || events.Count == 0 || events[^1].PressedButtons != PressedButtons.None)
        {
            return;
        }

        var released = events.Count(e => e.Kind == InputEventKind.ButtonUp);
        if (released >= spec.Kind.ExpectedPressCount())
        {
            IsTargetDone = true;
            Feedback = "✓ Erfasst – das nächste Ziel kommt gleich.";
        }
    }

    protected override string InstructionFor(ClickTrialSpec spec) => ClickTaskTexts.Instruction(spec.Kind);

    protected override string TaskNameFor(ClickTrialSpec spec) => ClickTaskTexts.TaskName(spec.Kind);

    protected override IEnumerable<string> SummarizeResults(IReadOnlyList<TrialRecord<ClickTrialSpec, ScreenRect, ClickTrialEvaluation>> results) =>
        ClickBatterySummary.Create(results).Select(s => FormatSummary(s, ClickTaskTexts.TaskName, ClickTaskTexts.Outcome));
}
