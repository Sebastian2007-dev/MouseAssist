using MouseAssist.Core.Input;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Clicks;
using MouseAssist.Diagnostics.Trials;

namespace MouseAssist.Diagnostics.Drag;

/// <summary>Drag-Versuch in Layout-Einheiten: Objekt und Ablagezone liegen symmetrisch um den Flächenmittelpunkt.</summary>
/// <param name="Distance">Abstand Objektmitte → Zonenmitte.</param>
/// <param name="AngleDegrees">Richtung Objekt → Zone.</param>
public sealed record DragTrialSpec(
    int Index,
    bool IsPractice,
    double ObjectSize,
    double ZoneSize,
    double Distance,
    double AngleDegrees) : ITrialSpec;

/// <summary>Platzierung in Bildschirmpixeln.</summary>
public readonly record struct DragTrialLayout(ScreenRect DragObject, ScreenRect DropZone);

public enum DragTrialOutcome
{
    /// <summary>Objekt bewusst gezogen und in der Zone abgelegt.</summary>
    Success,

    NoPress,

    WrongButton,

    /// <summary>Down nicht auf dem Objekt.</summary>
    MissedObject,

    PressNotReleased,

    /// <summary>Losgelassen, bevor die Drag-Schwelle überschritten war (wirkt wie ein Klick).</summary>
    NotDragged,

    /// <summary>Gezogen, aber außerhalb der Zone losgelassen (zu früh oder daneben).</summary>
    DroppedOutsideTarget,

    /// <summary>Mehr als ein Tastendruck (z. B. neu angesetzt).</summary>
    ExtraPresses,
}

/// <param name="StartDelay">Startverzögerung: Down bis Überschreiten der Drag-Schwelle.</param>
/// <param name="DragDuration">Drag-Beginn bis Up.</param>
/// <param name="DropDeviation">Abstand der Up-Position zur Zonenmitte in Pixeln.</param>
/// <param name="DropDistanceOutsideZone">Abstand der Up-Position zur Zone (0 = innerhalb).</param>
public sealed record DragTrialEvaluation(
    DragTrialOutcome Outcome,
    int PressCount,
    TimeSpan? StartDelay,
    TimeSpan? DragDuration,
    double? DropDeviation,
    double? DropDistanceOutsideZone,
    IReadOnlyList<ButtonPress> Presses);

/// <summary>
/// Erwartete Aktion: ein linker Druck auf dem Objekt, Bewegung über die Drag-Schwelle, Up in der Ablagezone.
/// Bewertet wird der erste Druck. Prüfreihenfolge: kein Druck → falsche Taste → Objekt verfehlt → nicht losgelassen →
/// nicht gezogen → außerhalb abgelegt → zusätzliche Drücke.
/// </summary>
public static class DragTrialEvaluator
{
    public static DragTrialEvaluation Evaluate(DragTrialLayout layout, IReadOnlyList<InputEvent> events, GestureThresholds thresholds)
    {
        var presses = ButtonPressExtractor.Extract(events, thresholds);
        var first = presses.FirstOrDefault(p => p.Button == MouseButton.Left);

        TimeSpan? dragDuration = first?.DragStartTime is { } dragStart && first.UpTime is { } up ? up - dragStart : null;
        double? deviation = first?.UpPosition is { } upPos ? layout.DropZone.Center.DistanceTo(upPos) : null;
        double? outside = first?.UpPosition is { } upPos2 ? layout.DropZone.DistanceTo(upPos2) : null;

        return new DragTrialEvaluation(
            Classify(layout, presses, first),
            presses.Count,
            first?.DragStartDelay,
            dragDuration,
            deviation,
            outside,
            presses);
    }

    private static DragTrialOutcome Classify(DragTrialLayout layout, IReadOnlyList<ButtonPress> presses, ButtonPress? first)
    {
        if (presses.Count == 0)
        {
            return DragTrialOutcome.NoPress;
        }

        if (first is null || presses.Any(p => p.Button != MouseButton.Left))
        {
            return DragTrialOutcome.WrongButton;
        }

        if (!layout.DragObject.Contains(first.DownPosition))
        {
            return DragTrialOutcome.MissedObject;
        }

        if (!first.IsReleased)
        {
            return DragTrialOutcome.PressNotReleased;
        }

        if (!first.ExceededDragArea)
        {
            return DragTrialOutcome.NotDragged;
        }

        if (!layout.DropZone.Contains(first.UpPosition!.Value))
        {
            return DragTrialOutcome.DroppedOutsideTarget;
        }

        return presses.Count > 1 ? DragTrialOutcome.ExtraPresses : DragTrialOutcome.Success;
    }
}

public sealed class DragTrialProtocol : ITrialProtocol<DragTrialSpec, DragTrialLayout, DragTrialEvaluation>
{
    public DragTrialProtocol(GestureThresholds thresholds, TimeSpan settleTime)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        Thresholds = thresholds;
        SettleTime = settleTime;
    }

    public GestureThresholds Thresholds { get; }

    public TimeSpan SettleTime { get; }

    /// <summary>Abgeschlossen nach dem ersten losgelassenen Druck und der Wartezeit; ein Versuch = ein Ablegen.</summary>
    public bool IsComplete(DragTrialSpec spec, DragTrialLayout layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now) =>
        PressCompletion.IsSettled(ButtonPressExtractor.Extract(events, Thresholds), 1, now, SettleTime);

    public DragTrialEvaluation Evaluate(DragTrialSpec spec, DragTrialLayout layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now) =>
        DragTrialEvaluator.Evaluate(layout, events, Thresholds);
}

/// <summary>Umfang der Drag-Aufgabe; Startwerte (TESTKONZEPT.md: 20 Wiederholungen), Größen eigene Annahmen.</summary>
public sealed record DragBatteryOptions
{
    public double ObjectSize { get; init; } = 64;

    public IReadOnlyList<double> ZoneSizes { get; init; } = [96, 160];

    public IReadOnlyList<double> Distances { get; init; } = [250, 450];

    public int Trials { get; init; } = 20;

    public int PracticeTrials { get; init; } = 3;
}

public static class DragBatteryPlanner
{
    /// <summary>Übung zuerst, danach ausbalancierte Kombinationen aus Zonengröße und Abstand in zufälliger Reihenfolge.</summary>
    public static IReadOnlyList<DragTrialSpec> Create(DragBatteryOptions options, int seed)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.ZoneSizes.Count == 0 || options.Distances.Count == 0 || options.ObjectSize <= 0
            || options.ZoneSizes.Any(z => z <= 0) || options.Distances.Any(d => d < 0)
            || options.Trials < 0 || options.PracticeTrials < 0)
        {
            throw new ArgumentException("Ungültige Drag-Optionen.", nameof(options));
        }

#pragma warning disable CA5394 // Nur reproduzierbare Versuchsreihenfolge, nicht sicherheitsrelevant.
        var random = new Random(seed);
        var combos = options.ZoneSizes.SelectMany(z => options.Distances.Select(d => (Zone: z, Distance: d))).ToArray();
        var practice = Enumerable.Range(0, options.PracticeTrials).Select(_ => combos[random.Next(combos.Length)]).ToArray();
        var real = Enumerable.Range(0, options.Trials).Select(i => combos[i % combos.Length]).ToArray();
        random.Shuffle(real);

        return practice.Select(c => (c, true)).Concat(real.Select(c => (c, false)))
            .Select((x, i) => new DragTrialSpec(i, x.Item2, options.ObjectSize, x.c.Zone, x.c.Distance, random.NextDouble() * 360))
            .ToArray();
#pragma warning restore CA5394
    }
}

public static class DragBatterySummary
{
    public static IReadOnlyList<TaskSummary<string, DragTrialOutcome>> Create(
        IEnumerable<TrialRecord<DragTrialSpec, DragTrialLayout, DragTrialEvaluation>> results) =>
        TaskSummary.Create(results, _ => "Drag", e => e.Outcome, DragTrialOutcome.Success);
}
