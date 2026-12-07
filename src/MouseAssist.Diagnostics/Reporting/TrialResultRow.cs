using MouseAssist.Core.Input;
using MouseAssist.Core.Time;

namespace MouseAssist.Diagnostics.Reporting;

/// <summary>
/// Aufgabenunabhängige, flache Sicht auf einen Versuch für Statistik und Export.
/// Bedingungen und Messwerte sind benannte Zahlen (Einheiten im Namen: Ms = Millisekunden, Px = physische Pixel,
/// Dip = geräteunabhängige Layout-Einheiten). Fehlende Messwerte werden weggelassen, nicht als 0 eingetragen.
/// </summary>
/// <param name="Task">Stabiler Aufgabenschlüssel, siehe <see cref="TaskKeys"/>.</param>
/// <param name="Outcome">Name des Ergebnisses; null bei übersprungenen Versuchen.</param>
/// <param name="Events">Rohereignisse des Versuchs (nur exportiert, wenn ausdrücklich gewählt).</param>
public sealed record TrialResultRow(
    string Task,
    int TrialIndex,
    bool IsPractice,
    bool Skipped,
    string? Outcome,
    bool? IsSuccess,
    MonotonicTimestamp StartTime,
    MonotonicTimestamp EndTime,
    IReadOnlyDictionary<string, double> Conditions,
    IReadOnlyDictionary<string, double> Metrics,
    IReadOnlyList<InputEvent> Events)
{
    public TimeSpan Duration => EndTime - StartTime;

    /// <summary>Gültig für die Auswertung: kein Übungs- und kein übersprungener Versuch.</summary>
    public bool IsValid => !IsPractice && !Skipped;
}

/// <summary>Stabile Aufgabenschlüssel (Export-Format; nicht umbenennen).</summary>
public static class TaskKeys
{
    public const string SingleClick = "click.single";
    public const string DoubleClick = "click.double";
    public const string SeparateClicks = "click.separate";
    public const string Drag = "drag";
    public const string ExplorerOpen = "explorer.open";
    public const string ExplorerMove = "explorer.move";
    public const string ExplorerRename = "explorer.rename";
    public const string Aim = "aim";

    /// <summary>Anzeigereihenfolge.</summary>
    public static IReadOnlyList<string> All { get; } =
        [SingleClick, DoubleClick, SeparateClicks, Drag, ExplorerOpen, ExplorerMove, ExplorerRename, Aim];

    public static string DisplayName(string task) => task switch
    {
        SingleClick => "Einzelklick",
        DoubleClick => "Doppelklick",
        SeparateClicks => "Getrennte Klicks",
        Drag => "Ziehen",
        ExplorerOpen => "Explorer: Öffnen",
        ExplorerMove => "Explorer: Verschieben",
        ExplorerRename => "Explorer: Umbenennen beginnen",
        Aim => "Zielen",
        _ => task,
    };
}

/// <summary>Stabile Messwertnamen (Export-Format; nicht umbenennen).</summary>
public static class MetricKeys
{
    /// <summary>Zielerfassungszeit: Anzeige der Aufgabe bis zum ersten Tastendruck.</summary>
    public const string AcquisitionMs = "acquisitionMs";

    /// <summary>Klickdrift: maximale Distanz zur Down-Position bis Up (TESTKONZEPT.md, Abschnitt 3).</summary>
    public const string MaxDriftPx = "maxDriftPx";

    /// <summary>Längste Haltedauer Down → Up der ausgewerteten linken Drücke.</summary>
    public const string MaxHoldMs = "maxHoldMs";

    public const string DownToDownMs = "downToDownMs";
    public const string UpToDownMs = "upToDownMs";
    public const string SecondClickOffsetPx = "secondClickOffsetPx";
    public const string DragStartDelayMs = "dragStartDelayMs";
    public const string DragDurationMs = "dragDurationMs";
    public const string DropDeviationPx = "dropDeviationPx";
    public const string DropOutsideZonePx = "dropOutsideZonePx";
    public const string UnintendedActions = "unintendedActions";

    /// <summary>Erscheinen des Ziels bis Bewegungsbeginn; ohne vorweggenommene Bewegungen.</summary>
    public const string ReactionTimeMs = "reactionTimeMs";

    public const string MovementTimeMs = "movementTimeMs";
    public const string ClickErrorPx = "clickErrorPx";
    public const string PeakSpeedPxPerS = "peakSpeedPxPerS";

    /// <summary>1 = über den hinteren Zielrand hinaus, 0 = nicht; Mittelwert = Overshoot-Quote.</summary>
    public const string Overshoot = "overshoot";

    /// <summary>Nur bei Overshoot: Strecke über den hinteren Zielrand hinaus.</summary>
    public const string OvershootPx = "overshootPx";

    public const string TargetEntries = "targetEntries";

    /// <summary>Ende der ersten Bewegung entlang der Achse relativ zur Zielmitte (negativ = davor).</summary>
    public const string PrimaryEndAlongPx = "primaryEndAlongPx";

    /// <summary>Ende der ersten Bewegung quer zur Achse (positiv = rechts der Bewegungsrichtung).</summary>
    public const string PrimaryEndLateralPx = "primaryEndLateralPx";

    /// <summary>1 = erste Bewegung endet vor dem vorderen Zielrand.</summary>
    public const string Undershoot = "undershoot";

    /// <summary>Nur bei Undershoot: Abstand zum vorderen Zielrand.</summary>
    public const string UndershootPx = "undershootPx";

    /// <summary>1 = erste Bewegung endet seitlich neben dem Ziel.</summary>
    public const string LateralMiss = "lateralMiss";

    /// <summary>Fitts-Schwierigkeit log2(Abstand/Durchmesser + 1) in bit.</summary>
    public const string IndexOfDifficultyBits = "indexOfDifficultyBits";

    /// <summary>Durchsatz = Schwierigkeit / Bewegungszeit in bit/s, nur Treffer.</summary>
    public const string ThroughputBitsPerS = "throughputBitsPerS";

    public static string DisplayName(string metric) => metric switch
    {
        AcquisitionMs => "Zielerfassungszeit (ms)",
        MaxDriftPx => "Klickdrift max. (px)",
        DownToDownMs => "Doppelklickintervall Down→Down (ms)",
        UpToDownMs => "Pause Up1→Down2 (ms)",
        SecondClickOffsetPx => "Ortsabstand 2. Klick (px)",
        DragStartDelayMs => "Drag-Startverzögerung (ms)",
        DragDurationMs => "Drag-Dauer (ms)",
        DropDeviationPx => "Ablage-Abweichung zur Zonenmitte (px)",
        DropOutsideZonePx => "Ablage außerhalb der Zone (px)",
        UnintendedActions => "Unbeabsichtigte Aktionen",
        ReactionTimeMs => "Reaktionszeit (ms)",
        MovementTimeMs => "Bewegungszeit (ms)",
        ClickErrorPx => "Abstand Klick–Zielmitte (px)",
        PeakSpeedPxPerS => "Spitzengeschwindigkeit (px/s)",
        Overshoot => "Overshoot (Anteil)",
        OvershootPx => "Overshoot-Strecke (px)",
        TargetEntries => "Eintritte ins Ziel",
        PrimaryEndAlongPx => "Ende 1. Bewegung längs zur Zielmitte (px)",
        PrimaryEndLateralPx => "Ende 1. Bewegung seitlich (px)",
        Undershoot => "Undershoot (Anteil)",
        UndershootPx => "Undershoot-Strecke (px)",
        LateralMiss => "Seitlich daneben (Anteil)",
        _ => metric,
    };
}
