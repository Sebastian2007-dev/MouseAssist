using MouseAssist.App.Trials;
using MouseAssist.Core.Input;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Clicks;
using MouseAssist.Diagnostics.Drag;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Diagnostics.Trials;

namespace MouseAssist.App.Drag;

/// <summary>
/// Drag-Aufgabe (D05): blaues Quadrat in die grüne Zone ziehen. Wie in Windows folgt das Objekt dem Zeiger erst,
/// wenn die Bewegung die Drag-Schwelle überschreitet.
/// </summary>
internal sealed class DragTasksViewModel(TimeProvider timeProvider, Func<GestureThresholds> thresholds)
    : TrialRunnerViewModel<DragTrialSpec, DragTrialLayout, DragTrialEvaluation>(timeProvider, thresholds, "Ziehaufgaben _starten")
{
    private bool _isVisible;
    private double _objectHomeLeft;
    private double _objectHomeTop;
    private double _objectLeft;
    private double _objectTop;
    private double _objectSize;
    private double _zoneLeft;
    private double _zoneTop;
    private double _zoneSize;
    private bool _isZoneHighlighted;

    public bool IsVisible { get => _isVisible; private set => SetProperty(ref _isVisible, value); }

    public double ObjectLeft { get => _objectLeft; private set => SetProperty(ref _objectLeft, value); }

    public double ObjectTop { get => _objectTop; private set => SetProperty(ref _objectTop, value); }

    public double ObjectSize { get => _objectSize; private set => SetProperty(ref _objectSize, value); }

    public double ZoneLeft { get => _zoneLeft; private set => SetProperty(ref _zoneLeft, value); }

    public double ZoneTop { get => _zoneTop; private set => SetProperty(ref _zoneTop, value); }

    public double ZoneSize { get => _zoneSize; private set => SetProperty(ref _zoneSize, value); }

    public bool IsZoneHighlighted { get => _isZoneHighlighted; private set => SetProperty(ref _isZoneHighlighted, value); }

    protected override string TaskGroup => "drag";

    protected override IReadOnlyList<TrialResultRow> ToRows(IReadOnlyList<TrialRecord<DragTrialSpec, DragTrialLayout, DragTrialEvaluation>> results) =>
        TrialRows.FromDrag(results);

    protected override TrialSession<DragTrialSpec, DragTrialLayout, DragTrialEvaluation> CreateSession(int seed) =>
        new(DragBatteryPlanner.Create(new DragBatteryOptions(), seed), new DragTrialProtocol(Thresholds, SettleTime));

    protected override DragTrialLayout PresentTrial(DragTrialSpec spec, ITargetSurface surface)
    {
        var angle = spec.AngleDegrees * Math.PI / 180;
        var (dx, dy) = (spec.Distance / 2 * Math.Cos(angle), spec.Distance / 2 * Math.Sin(angle));

        ObjectSize = spec.ObjectSize;
        _objectHomeLeft = PlaceCentered(surface.SurfaceWidth, -dx, spec.ObjectSize);
        _objectHomeTop = PlaceCentered(surface.SurfaceHeight, -dy, spec.ObjectSize);
        ObjectLeft = _objectHomeLeft;
        ObjectTop = _objectHomeTop;

        ZoneSize = spec.ZoneSize;
        ZoneLeft = PlaceCentered(surface.SurfaceWidth, dx, spec.ZoneSize);
        ZoneTop = PlaceCentered(surface.SurfaceHeight, dy, spec.ZoneSize);
        IsZoneHighlighted = false;
        IsVisible = true;

        return new DragTrialLayout(
            surface.ToScreen(ObjectLeft, ObjectTop, ObjectSize, ObjectSize),
            surface.ToScreen(ZoneLeft, ZoneTop, ZoneSize, ZoneSize));
    }

    protected override void UpdateLiveView(DragTrialSpec spec, DragTrialLayout layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now)
    {
        if (Surface is null || events.Count == 0)
        {
            return;
        }

        var press = ButtonPressExtractor.Extract(events, Thresholds).FirstOrDefault(p => p.Button == MouseButton.Left);
        if (press is { IsReleased: true } && events[^1].PressedButtons == PressedButtons.None)
        {
            Feedback = "✓ Erfasst – die nächste Aufgabe kommt gleich.";
        }

        if (press is not { ExceededDragArea: true } || !layout.DragObject.Contains(press.DownPosition))
        {
            return;
        }

        // Objekt folgt dem Zeiger um den Versatz seit Down; nach dem Loslassen bleibt es an der Ablagestelle.
        var pointer = press.UpPosition ?? events[^1].Position;
        var down = Surface.FromScreen(press.DownPosition);
        var current = Surface.FromScreen(pointer);
        ObjectLeft = _objectHomeLeft + (current.X - down.X);
        ObjectTop = _objectHomeTop + (current.Y - down.Y);
        IsZoneHighlighted = layout.DropZone.Contains(pointer);
    }

    protected override void HideTrial() => IsVisible = false;

    protected override string InstructionFor(DragTrialSpec spec) =>
        "Ziehen Sie das blaue Quadrat in das grüne Feld und lassen Sie es dort los.";

    protected override string TaskNameFor(DragTrialSpec spec) => "Ziehen";

    protected override IEnumerable<string> SummarizeResults(IReadOnlyList<TrialRecord<DragTrialSpec, DragTrialLayout, DragTrialEvaluation>> results) =>
        DragBatterySummary.Create(results).Select(s => FormatSummary(s, _ => "Ziehen", Outcome));

    internal static string Outcome(DragTrialOutcome outcome) => outcome switch
    {
        DragTrialOutcome.Success => "erfolgreich",
        DragTrialOutcome.NoPress => "kein Tastendruck",
        DragTrialOutcome.WrongButton => "falsche Taste",
        DragTrialOutcome.MissedObject => "Objekt verfehlt",
        DragTrialOutcome.PressNotReleased => "nicht losgelassen",
        DragTrialOutcome.NotDragged => "nicht gezogen",
        DragTrialOutcome.DroppedOutsideTarget => "außerhalb abgelegt",
        DragTrialOutcome.ExtraPresses => "neu angesetzt",
        _ => outcome.ToString(),
    };
}
