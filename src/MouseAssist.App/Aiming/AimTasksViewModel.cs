using System.Globalization;
using System.Windows;
using MouseAssist.App.Trials;
using MouseAssist.Core.Input;
using MouseAssist.Diagnostics.Aiming;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Diagnostics.Trials;

namespace MouseAssist.App.Aiming;

/// <summary>
/// Zielen: Kreis erscheint nach zufälliger Wartezeit im vorgegebenen Abstand und Richtung zum Zeiger; so schnell und
/// genau wie möglich anklicken. Misst Reaktionszeit, Treffer, Overshoot je Richtung.
/// Bekannte Grenze: das Erscheinen wird beim Setzen des Ziels gestempelt, die Bildschirmausgabe folgt etwa ein Bild später.
/// </summary>
internal sealed class AimTasksViewModel(TimeProvider timeProvider, Func<GestureThresholds> thresholds)
    : TrialRunnerViewModel<AimTrialSpec, AimTrialLayout, AimTrialEvaluation>(timeProvider, thresholds, "Zielen _starten")
{
    private bool _isTargetVisible;
    private bool _isWaiting;
    private double _targetLeft;
    private double _targetTop;
    private double _targetSize;

    public bool IsTargetVisible { get => _isTargetVisible; private set => SetProperty(ref _isTargetVisible, value); }

    /// <summary>Vorperiode: Ziel noch nicht sichtbar.</summary>
    public bool IsWaiting { get => _isWaiting; private set => SetProperty(ref _isWaiting, value); }

    public double TargetLeft { get => _targetLeft; private set => SetProperty(ref _targetLeft, value); }

    public double TargetTop { get => _targetTop; private set => SetProperty(ref _targetTop, value); }

    public double TargetSize { get => _targetSize; private set => SetProperty(ref _targetSize, value); }

    protected override string TaskGroup => "aim";

    protected override IReadOnlyList<TrialResultRow> ToRows(IReadOnlyList<TrialRecord<AimTrialSpec, AimTrialLayout, AimTrialEvaluation>> results) =>
        TrialRows.FromAiming(results);

    protected override TrialSession<AimTrialSpec, AimTrialLayout, AimTrialEvaluation> CreateSession(int seed) =>
        new(AimBatteryPlanner.Create(new AimBatteryOptions(), seed), new AimTrialProtocol());

    protected override TimeSpan PresentationDelay(AimTrialSpec spec) => spec.Foreperiod;

    protected override AimTrialLayout PresentTrial(AimTrialSpec spec, ITargetSurface surface)
    {
        var start = LastPointerPosition is { } p ? surface.FromScreen(p) : new Point(surface.SurfaceWidth / 2, surface.SurfaceHeight / 2);
        var size = spec.TargetSize;
        var center = PlaceTarget(surface, start, spec.Distance, spec.AngleDegrees, size);

        TargetSize = size;
        TargetLeft = center.X - (size / 2);
        TargetTop = center.Y - (size / 2);
        IsWaiting = false;
        IsTargetVisible = true;

        var screen = surface.ToScreen(TargetLeft, TargetTop, size, size);
        var startRect = surface.ToScreen(start.X, start.Y, 0, 0);
        var startScreen = LastPointerPosition ?? new ScreenPoint(startRect.Left, startRect.Top);
        return new AimTrialLayout(screen.Center, screen.Width / 2.0, startScreen, Now());
    }

    protected override void HideTrial()
    {
        IsTargetVisible = false;
        IsWaiting = Session?.State == TrialSessionState.Running;
    }

    protected override void OnTrialCompleted(TrialRecord<AimTrialSpec, AimTrialLayout, AimTrialEvaluation> record)
    {
        IsTargetVisible = false;
        if (record.Evaluation is not { } e)
        {
            return;
        }

        var verdict = e.Outcome switch
        {
            AimTrialOutcome.Hit => "Treffer",
            AimTrialOutcome.Miss => "Daneben",
            AimTrialOutcome.WrongButton => "Andere Taste",
            _ => "Kein Klick",
        };
        var time = e.TimeToClick is { } t ? string.Format(CultureInfo.CurrentCulture, " · {0:0} ms", t.TotalMilliseconds) : string.Empty;
        var reaction = e.ReactionTime is { } rt && !e.Anticipated ? string.Format(CultureInfo.CurrentCulture, " (Reaktion {0:0} ms)", rt.TotalMilliseconds) : string.Empty;
        Feedback = verdict + time + reaction + (e.Overshoot ? " · übers Ziel hinaus" : string.Empty);
    }

    protected override string InstructionFor(AimTrialSpec spec) =>
        "Klicken Sie den Kreis so schnell und genau wie möglich an, sobald er erscheint.";

    protected override string TaskNameFor(AimTrialSpec spec) => "Zielen";

    protected override IEnumerable<string> SummarizeResults(IReadOnlyList<TrialRecord<AimTrialSpec, AimTrialLayout, AimTrialEvaluation>> results) => [];

    /// <summary>Ziel in gewünschter Richtung; passt es nicht auf die Fläche, wird die Gegenrichtung bzw. ein kürzerer Abstand genutzt.</summary>
    private static Point PlaceTarget(ITargetSurface surface, Point start, double distance, double angleDegrees, double size)
    {
        var margin = SurfaceMargin + (size / 2);
        bool Fits(Point c) => c.X >= margin && c.Y >= margin && c.X <= surface.SurfaceWidth - margin && c.Y <= surface.SurfaceHeight - margin;
        Point At(double angle, double d) => new(start.X + (d * Math.Cos(angle * Math.PI / 180)), start.Y + (d * Math.Sin(angle * Math.PI / 180)));

        for (var d = distance; d >= Math.Min(distance, 80); d *= 0.8)
        {
            foreach (var angle in new[] { angleDegrees, angleDegrees + 180 })
            {
                if (At(angle, d) is var c && Fits(c))
                {
                    return c;
                }
            }
        }

        var fallback = At(angleDegrees, distance);
        return new Point(
            Math.Clamp(fallback.X, margin, Math.Max(margin, surface.SurfaceWidth - margin)),
            Math.Clamp(fallback.Y, margin, Math.Max(margin, surface.SurfaceHeight - margin)));
    }
}
