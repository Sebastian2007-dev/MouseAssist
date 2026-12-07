using MouseAssist.Core.Input;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Diagnostics.Trials;

namespace MouseAssist.Diagnostics.Aiming;

/// <summary>Zielen-Versuch in Layout-Einheiten: rundes Ziel im Abstand <see cref="Distance"/> vom Zeiger.</summary>
/// <param name="TargetSize">Durchmesser.</param>
/// <param name="AngleDegrees">Gewünschte Richtung Zeiger → Ziel (0° = rechts, 90° = unten). Die tatsächliche Richtung kann
/// abweichen, wenn das Ziel sonst außerhalb der Fläche läge; ausgewertet wird immer die tatsächliche.</param>
/// <param name="Foreperiod">Zufällige Wartezeit vor dem Erscheinen, damit der Zeitpunkt nicht vorhersehbar ist.</param>
public sealed record AimTrialSpec(
    int Index,
    bool IsPractice,
    double TargetSize,
    double Distance,
    double AngleDegrees,
    TimeSpan Foreperiod) : ITrialSpec;

/// <summary>Platzierung in Bildschirmpixeln.</summary>
/// <param name="Start">Zeigerposition beim Erscheinen des Ziels.</param>
/// <param name="Onset">Zeitpunkt, zu dem das Ziel sichtbar wurde.</param>
public readonly record struct AimTrialLayout(ScreenPoint TargetCenter, double TargetRadius, ScreenPoint Start, MonotonicTimestamp Onset);

public enum AimTrialOutcome
{
    Hit,

    /// <summary>Geklickt, aber außerhalb des Ziels.</summary>
    Miss,

    WrongButton,

    NoClick,
}

/// <summary>Hauptrichtung der Bewegung (Bildschirmkoordinaten, y nach unten), je 90°-Sektor.</summary>
public enum AimDirection
{
    Right,
    Down,
    Left,
    Up,
}

/// <param name="ReactionTime">Erscheinen bis Bewegungsbeginn; null ohne Bewegung vor dem Klick.</param>
/// <param name="Anticipated">Bewegung schon vor <see cref="AimTrialEvaluator.MinimumReactionTime"/> – keine echte Reaktion (z. B. Zeiger war noch in Bewegung).</param>
/// <param name="MovementTime">Bewegungsbeginn bis Klick.</param>
/// <param name="TimeToClick">Erscheinen bis Klick.</param>
/// <param name="ClickError">Abstand Klickposition → Zielmitte in Pixeln.</param>
/// <param name="Overshoot">Zeiger ist vor dem Klick in Bewegungsrichtung über den hinteren Zielrand plus Toleranz (<see cref="AimTrialEvaluator.OvershootTolerance"/> · Abstand) hinausgegangen.</param>
/// <param name="OvershootDistance">Wie weit über den hinteren Zielrand hinaus (0 ohne Overshoot).</param>
/// <param name="TargetEntries">Wie oft der Zeiger vor dem Klick in das Ziel hineinbewegt wurde (über 1 = Korrekturen).</param>
/// <param name="PrimaryEndAlong">Ende der ersten Bewegung entlang der Achse relativ zur Zielmitte (negativ = davor, positiv = dahinter).</param>
/// <param name="PrimaryEndLateral">Ende der ersten Bewegung quer zur Achse (positiv = rechts der Bewegungsrichtung).</param>
/// <param name="Undershoot">Erste Bewegung endet weiter als <see cref="AimTrialEvaluator.UndershootTolerance"/> · Abstand vor dem vorderen Zielrand.</param>
/// <param name="UndershootDistance">Abstand zum vorderen Zielrand (0 ohne Undershoot).</param>
/// <param name="LateralMiss">Erste Bewegung endet seitlich weiter als Zielradius + <see cref="AimTrialEvaluator.LateralTolerance"/> · Abstand von der Achse entfernt.</param>
/// <param name="IndexOfDifficulty">Schwierigkeit nach Fitts (Shannon-Form) in bit: log2(Abstand / Zieldurchmesser + 1).</param>
public sealed record AimTrialEvaluation(
    AimTrialOutcome Outcome,
    AimDirection Direction,
    double DirectionDegrees,
    double TargetDistance,
    TimeSpan? ReactionTime,
    bool Anticipated,
    TimeSpan? MovementTime,
    TimeSpan? TimeToClick,
    double? ClickError,
    double? PeakSpeed,
    bool Overshoot,
    double OvershootDistance,
    int TargetEntries,
    double? PrimaryEndAlong = null,
    double? PrimaryEndLateral = null,
    bool Undershoot = false,
    double UndershootDistance = 0,
    bool LateralMiss = false,
    double IndexOfDifficulty = 0)
{
    /// <summary>Durchsatz in bit/s = Schwierigkeit / Bewegungszeit; nur bei Treffern (Fehlklicks verfälschen ihn).</summary>
    public double? Throughput => Outcome == AimTrialOutcome.Hit && MovementTime is { TotalSeconds: > 0 } mt && IndexOfDifficulty > 0
        ? IndexOfDifficulty / mt.TotalSeconds
        : null;
}

/// <summary>
/// Bewertet einen Zielen-Versuch anhand des ersten Tastendrucks. Overshoot wird entlang der Achse Start → Zielmitte
/// gemessen: Projektion der Zeigerposition größer als Zielabstand plus Radius.
/// </summary>
public static class AimTrialEvaluator
{
    /// <summary>Bewegung ab dieser Distanz zum Start gilt als Bewegungsbeginn (filtert Sensorrauschen).</summary>
    public const double MovementThreshold = 3;

    /// <summary>Kürzere Reaktionszeiten gelten als vorweggenommen (Annahme, übliche Untergrenze für einfache Reaktionen).</summary>
    public static readonly TimeSpan MinimumReactionTime = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Toleranzen der ersten Bewegung als Anteil des Abstands, zusätzlich zum Zielradius: die erste schnelle Bewegung
    /// endet normalerweise etwas vor dem Ziel und streut mit der Strecke. Projektannahmen (H), nach dem Pilot kalibrieren.
    /// </summary>
    public const double UndershootTolerance = 0.10;

    public const double LateralTolerance = 0.05;

    public const double OvershootTolerance = 0.05;

    /// <summary>Fitts-Schwierigkeit (Shannon-Form) in bit.</summary>
    public static double IndexOfDifficulty(double distance, double radius) =>
        radius > 0 && distance > 0 ? Math.Log2((distance / (2 * radius)) + 1) : 0;

    /// <summary>Mindestzeitfenster für die Geschwindigkeitsberechnung, damit Ereignis-Jitter keine Spitzen erzeugt.</summary>
    private static readonly TimeSpan SpeedWindow = TimeSpan.FromMilliseconds(20);

    public static AimTrialEvaluation Evaluate(AimTrialLayout layout, IReadOnlyList<InputEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);

        var dx = (double)layout.TargetCenter.X - layout.Start.X;
        var dy = (double)layout.TargetCenter.Y - layout.Start.Y;
        var distance = Math.Sqrt((dx * dx) + (dy * dy));
        var degrees = NormalizeDegrees(Math.Atan2(dy, dx) * 180 / Math.PI);

        var downIndex = -1;
        for (var i = 0; i < events.Count; i++)
        {
            if (events[i].Kind == InputEventKind.ButtonDown)
            {
                downIndex = i;
                break;
            }
        }

        // Bis einschließlich Down auswerten; danach zählt die Bewegung nicht mehr zum Zielen.
        var path = downIndex < 0 ? events : events.Take(downIndex + 1).ToArray();

        TimeSpan? reaction = null;
        MonotonicTimestamp? movementStart = null;
        foreach (var e in path)
        {
            if (e.Position.DistanceTo(layout.Start) > MovementThreshold)
            {
                movementStart = e.Timestamp;
                reaction = e.Timestamp - layout.Onset;
                break;
            }
        }

        var (overshoot, overshootDistance, entries) = AnalyzePath(layout, path, dx, dy, distance);
        var primary = PrimaryEnd(layout, path, dx, dy, distance);

        if (downIndex < 0)
        {
            return new AimTrialEvaluation(
                AimTrialOutcome.NoClick, DirectionOf(degrees), degrees, distance, reaction, IsAnticipated(reaction),
                null, null, null, PeakSpeed(path), overshoot, overshootDistance, entries,
                primary?.Along, primary?.Lateral, primary?.Undershoot ?? false, primary?.UndershootDistance ?? 0, primary?.LateralMiss ?? false,
                IndexOfDifficulty(distance, layout.TargetRadius));
        }

        var down = events[downIndex];
        var clickError = down.Position.DistanceTo(layout.TargetCenter);
        var outcome = down.Button != MouseButton.Left
            ? AimTrialOutcome.WrongButton
            : clickError <= layout.TargetRadius ? AimTrialOutcome.Hit : AimTrialOutcome.Miss;

        return new AimTrialEvaluation(
            outcome,
            DirectionOf(degrees),
            degrees,
            distance,
            reaction,
            IsAnticipated(reaction),
            movementStart is { } start ? down.Timestamp - start : null,
            down.Timestamp - layout.Onset,
            clickError,
            PeakSpeed(path),
            overshoot,
            overshootDistance,
            entries,
            primary?.Along,
            primary?.Lateral,
            primary?.Undershoot ?? false,
            primary?.UndershootDistance ?? 0,
            primary?.LateralMiss ?? false,
            IndexOfDifficulty(distance, layout.TargetRadius));
    }

    public static AimDirection DirectionOf(double degrees) => NormalizeDegrees(degrees) switch
    {
        >= 315 or < 45 => AimDirection.Right,
        < 135 => AimDirection.Down,
        < 225 => AimDirection.Left,
        _ => AimDirection.Up,
    };

    private static bool IsAnticipated(TimeSpan? reaction) => reaction is { } r && r < MinimumReactionTime;

    private static (bool Overshoot, double Distance, int Entries) AnalyzePath(
        AimTrialLayout layout, IReadOnlyList<InputEvent> path, double dx, double dy, double distance)
    {
        var entries = 0;
        var inside = layout.Start.DistanceTo(layout.TargetCenter) <= layout.TargetRadius;
        var maxProjection = double.NegativeInfinity;
        foreach (var e in path)
        {
            var nowInside = e.Position.DistanceTo(layout.TargetCenter) <= layout.TargetRadius;
            if (nowInside && !inside)
            {
                entries++;
            }

            inside = nowInside;
            if (distance > 0)
            {
                var projection = ((((double)e.Position.X - layout.Start.X) * dx) + (((double)e.Position.Y - layout.Start.Y) * dy)) / distance;
                maxProjection = Math.Max(maxProjection, projection);
            }
        }

        // Startet der Zeiger bereits im Ziel, ist Overshoot nicht definiert. Strecke ab dem Zielrand, gezählt erst über der Toleranz.
        var farEdge = distance + layout.TargetRadius;
        if (distance <= layout.TargetRadius || maxProjection <= farEdge + (OvershootTolerance * distance))
        {
            return (false, 0, entries);
        }

        return (true, maxProjection - farEdge, entries);
    }

    /// <summary>Anteil der Spitzengeschwindigkeit, unter dem die erste Bewegung als beendet gilt.</summary>
    public const double PrimaryEndSpeedFraction = 0.2;

    /// <summary>
    /// Ende der ersten (ballistischen) Bewegung: erste Stelle nach der Spitzengeschwindigkeit, an der das Tempo unter
    /// <see cref="PrimaryEndSpeedFraction"/> der Spitze fällt; ohne solche Stelle die Klickposition. Eine Pause ohne Ereignisse
    /// zählt als langsam, maßgeblich ist dann die letzte Position davor.
    /// </summary>
    private static (double Along, double Lateral, bool Undershoot, double UndershootDistance, bool LateralMiss)? PrimaryEnd(
        AimTrialLayout layout, IReadOnlyList<InputEvent> path, double dx, double dy, double distance)
    {
        if (distance <= layout.TargetRadius || path.Count < 2)
        {
            return null;
        }

        var speeds = WindowedSpeeds(path);
        if (speeds.Count == 0)
        {
            return null;
        }

        var peakIndex = 0;
        for (var k = 1; k < speeds.Count; k++)
        {
            if (speeds[k].Speed > speeds[peakIndex].Speed)
            {
                peakIndex = k;
            }
        }

        var end = path[^1].Position;
        for (var k = peakIndex + 1; k < speeds.Count; k++)
        {
            if (speeds[k].Speed < speeds[peakIndex].Speed * PrimaryEndSpeedFraction)
            {
                end = path[speeds[k].Index - 1].Position;
                break;
            }
        }

        var (ux, uy) = (dx / distance, dy / distance);
        var (px, py) = ((double)end.X - layout.Start.X, (double)end.Y - layout.Start.Y);
        var along = (px * ux) + (py * uy) - distance;
        var lateral = (px * -uy) + (py * ux);
        var nearEdge = -layout.TargetRadius;
        var undershoot = along < nearEdge - (UndershootTolerance * distance);
        var lateralMiss = Math.Abs(lateral) > layout.TargetRadius + (LateralTolerance * distance);
        return (along, lateral, undershoot, undershoot ? nearEdge - along : 0, lateralMiss);
    }

    /// <summary>Geschwindigkeit je Ereignis über ein Fenster von mindestens <see cref="SpeedWindow"/>.</summary>
    private static List<(int Index, double Speed)> WindowedSpeeds(IReadOnlyList<InputEvent> path)
    {
        var result = new List<(int, double)>();
        var j = 0;
        for (var i = 1; i < path.Count; i++)
        {
            while (j + 1 < i && path[i].Timestamp - path[j + 1].Timestamp >= SpeedWindow)
            {
                j++;
            }

            var dt = path[i].Timestamp - path[j].Timestamp;
            if (dt >= SpeedWindow)
            {
                result.Add((i, path[i].Position.DistanceTo(path[j].Position) / dt.TotalSeconds));
            }
        }

        return result;
    }

    private static double? PeakSpeed(IReadOnlyList<InputEvent> path)
    {
        double? peak = null;
        var j = 0;
        for (var i = 1; i < path.Count; i++)
        {
            // Frühestes j, sodass das Fenster j..i noch mindestens SpeedWindow lang ist.
            while (j + 1 < i && path[i].Timestamp - path[j + 1].Timestamp >= SpeedWindow)
            {
                j++;
            }

            var dt = path[i].Timestamp - path[j].Timestamp;
            if (dt < SpeedWindow)
            {
                continue;
            }

            var speed = path[i].Position.DistanceTo(path[j].Position) / dt.TotalSeconds;
            peak = peak is { } p ? Math.Max(p, speed) : speed;
        }

        return peak;
    }

    private static double NormalizeDegrees(double degrees)
    {
        var d = degrees % 360;
        return d < 0 ? d + 360 : d;
    }
}

/// <summary>Versuch endet, sobald nach einem Tastendruck im Versuch alle Tasten losgelassen sind (kein Nachlauf).</summary>
public sealed class AimTrialProtocol : ITrialProtocol<AimTrialSpec, AimTrialLayout, AimTrialEvaluation>
{
    public bool IsComplete(AimTrialSpec spec, AimTrialLayout layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now)
    {
        ArgumentNullException.ThrowIfNull(events);
        var sawDown = false;
        foreach (var e in events)
        {
            sawDown |= e.Kind == InputEventKind.ButtonDown;
        }

        return sawDown && events[^1].PressedButtons == PressedButtons.None;
    }

    public AimTrialEvaluation Evaluate(AimTrialSpec spec, AimTrialLayout layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now) =>
        AimTrialEvaluator.Evaluate(layout, events);
}

/// <summary>Umfang des Zielen-Tests. Alle Werte sind eigene Startannahmen, zu validieren.</summary>
public sealed record AimBatteryOptions
{
    public IReadOnlyList<double> TargetSizes { get; init; } = [24, 40, 64];

    public IReadOnlyList<double> Distances { get; init; } = [200, 350, 500];

    /// <summary>Gleichmäßig auf die vier Richtungen verteilt.</summary>
    public int Trials { get; init; } = 40;

    public int PracticeTrials { get; init; } = 4;

    /// <summary>Zufällige Abweichung von der Hauptrichtung (±).</summary>
    public double AngleJitterDegrees { get; init; } = 30;

    public TimeSpan MinForeperiod { get; init; } = TimeSpan.FromMilliseconds(500);

    public TimeSpan MaxForeperiod { get; init; } = TimeSpan.FromMilliseconds(1500);
}

/// <summary>Seed-basierter, reproduzierbarer Plan: Übung zuerst, danach gemischte Reihenfolge.</summary>
public static class AimBatteryPlanner
{
    public static IReadOnlyList<AimTrialSpec> Create(AimBatteryOptions options, int seed)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.TargetSizes.Count == 0 || options.Distances.Count == 0 || options.TargetSizes.Any(s => s <= 0) || options.Distances.Any(d => d <= 0))
        {
            throw new ArgumentException("Zielgrößen und Abstände müssen vorhanden und positiv sein.", nameof(options));
        }

        if (options.Trials < 0 || options.PracticeTrials < 0 || options.MinForeperiod < TimeSpan.Zero || options.MaxForeperiod < options.MinForeperiod)
        {
            throw new ArgumentException("Ungültige Anzahl oder Wartezeit.", nameof(options));
        }

        // Nicht sicherheitsrelevant: nur für reproduzierbare Versuchsreihenfolge.
#pragma warning disable CA5394
        var random = new Random(seed);
        var combos = options.TargetSizes.SelectMany(s => options.Distances.Select(d => (Size: s, Distance: d))).ToArray();

        var practice = Enumerable.Range(0, options.PracticeTrials)
            .Select(i => (combos[random.Next(combos.Length)], Direction: i % 4))
            .ToArray();
        var real = Enumerable.Range(0, options.Trials).Select(i => (combos[i % combos.Length], Direction: i % 4)).ToArray();
        random.Shuffle(real);

        var plan = new List<AimTrialSpec>();
        foreach (var ((combo, direction), isPractice) in practice.Select(p => (p, true)).Concat(real.Select(r => (r, false))))
        {
            var angle = (direction * 90) + ((random.NextDouble() * 2) - 1) * options.AngleJitterDegrees;
            var foreperiod = options.MinForeperiod + ((options.MaxForeperiod - options.MinForeperiod) * random.NextDouble());
            plan.Add(new AimTrialSpec(plan.Count, isPractice, combo.Size, combo.Distance, (angle + 360) % 360, foreperiod));
        }
#pragma warning restore CA5394

        return plan;
    }
}

/// <summary>Overshoot je Bewegungsrichtung über gültige, getroffene oder verfehlte Versuche.</summary>
/// <param name="MedianOvershootDistance">Median über Versuche mit Overshoot; null ohne Overshoot.</param>
/// <param name="Undershoots">Erste Bewegung endete vor dem Ziel.</param>
/// <param name="LateralMisses">Erste Bewegung endete seitlich neben dem Ziel.</param>
/// <param name="MedianLateralDistance">Median des Betrags der seitlichen Abweichung über diese Versuche.</param>
/// <param name="RightOfDirection">Davon rechts der Bewegungsrichtung (Rest links).</param>
public sealed record AimDirectionStatistics(
    AimDirection Direction,
    int Trials,
    int Overshoots,
    double? MedianOvershootDistance,
    int Undershoots = 0,
    double? MedianUndershootDistance = null,
    int LateralMisses = 0,
    double? MedianLateralDistance = null,
    int RightOfDirection = 0)
{
    public double? OvershootRate => Trials == 0 ? null : (double)Overshoots / Trials;

    public double? UndershootRate => Trials == 0 ? null : (double)Undershoots / Trials;

    public double? LateralRate => Trials == 0 ? null : (double)LateralMisses / Trials;

    public static IReadOnlyList<AimDirectionStatistics> Compute(IEnumerable<AimTrialEvaluation> evaluations)
    {
        ArgumentNullException.ThrowIfNull(evaluations);
        var list = evaluations.Where(e => e.Outcome is AimTrialOutcome.Hit or AimTrialOutcome.Miss).ToArray();
        return Enum.GetValues<AimDirection>().Select(direction =>
        {
            var group = list.Where(e => e.Direction == direction).ToArray();
            var overshoots = group.Where(e => e.Overshoot).Select(e => e.OvershootDistance).ToArray();
            var undershoots = group.Where(e => e.Undershoot).Select(e => e.UndershootDistance).ToArray();
            var laterals = group.Where(e => e.LateralMiss && e.PrimaryEndLateral is not null).Select(e => e.PrimaryEndLateral!.Value).ToArray();
            return new AimDirectionStatistics(
                direction,
                group.Length,
                overshoots.Length,
                Statistics.Distribution.Of(overshoots)?.Median,
                undershoots.Length,
                Statistics.Distribution.Of(undershoots)?.Median,
                laterals.Length,
                Statistics.Distribution.Of(laterals.Select(Math.Abs))?.Median,
                laterals.Count(l => l > 0));
        }).ToArray();
    }

    /// <summary>Wie <see cref="Compute"/>, aber aus exportierten Versuchszeilen (gültig, Treffer oder Fehlklick).</summary>
    public static IReadOnlyList<AimDirectionStatistics> FromRows(IEnumerable<TrialResultRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var list = rows
            .Where(r => r.Task == TaskKeys.Aim && r.IsValid && r.Outcome is nameof(AimTrialOutcome.Hit) or nameof(AimTrialOutcome.Miss))
            .Where(r => r.Conditions.ContainsKey("directionDeg") && r.Metrics.ContainsKey(MetricKeys.Overshoot))
            .ToArray();
        return Enum.GetValues<AimDirection>().Select(direction =>
        {
            var group = list.Where(r => AimTrialEvaluator.DirectionOf(r.Conditions["directionDeg"]) == direction).ToArray();
            var overshoots = group.Where(r => r.Metrics[MetricKeys.Overshoot] > 0).Select(r => r.Metrics.GetValueOrDefault(MetricKeys.OvershootPx)).ToArray();
            var undershoots = group.Where(r => r.Metrics.GetValueOrDefault(MetricKeys.Undershoot) > 0).Select(r => r.Metrics.GetValueOrDefault(MetricKeys.UndershootPx)).ToArray();
            var laterals = group.Where(r => r.Metrics.GetValueOrDefault(MetricKeys.LateralMiss) > 0 && r.Metrics.ContainsKey(MetricKeys.PrimaryEndLateralPx))
                .Select(r => r.Metrics[MetricKeys.PrimaryEndLateralPx]).ToArray();
            return new AimDirectionStatistics(
                direction,
                group.Length,
                overshoots.Length,
                Statistics.Distribution.Of(overshoots)?.Median,
                undershoots.Length,
                Statistics.Distribution.Of(undershoots)?.Median,
                laterals.Length,
                Statistics.Distribution.Of(laterals.Select(Math.Abs))?.Median,
                laterals.Count(l => l > 0));
        }).ToArray();
    }
}
