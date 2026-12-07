namespace MouseAssist.Diagnostics.Clicks;

/// <summary>
/// Ergebnis eines Versuchs. Bei mehreren Fehlern gilt der erste in der Prüfreihenfolge von
/// <see cref="ClickTrialEvaluator"/>; die Einzelmesswerte bleiben in der Auswertung erhalten.
/// </summary>
public enum ClickTrialOutcome
{
    /// <summary>Erwartete Aktion vollständig und ohne Fehler ausgeführt.</summary>
    Success,

    /// <summary>Kein Tastendruck.</summary>
    NoClick,

    /// <summary>Andere als die linke Taste gedrückt.</summary>
    WrongButton,

    /// <summary>Down außerhalb des Ziels.</summary>
    MissedTarget,

    /// <summary>Taste nicht losgelassen.</summary>
    PressNotReleased,

    /// <summary>Bewegung während des Drückens überschritt die Drag-Schwelle (Datei würde verschoben).</summary>
    DragTriggered,

    /// <summary>Up außerhalb des Ziels (Klick „abgerutscht“).</summary>
    ReleasedOutsideTarget,

    /// <summary>Doppelklick-Aufgabe: nur ein Klick.</summary>
    MissingSecondClick,

    /// <summary>Doppelklick-Aufgabe: zweiter Klick nach Ablauf der Doppelklickzeit.</summary>
    TooSlowForDoubleClick,

    /// <summary>Doppelklick-Aufgabe: zweiter Klick außerhalb des Doppelklick-Bereichs.</summary>
    TooFarForDoubleClick,

    /// <summary>Getrennte Klicks: Windows würde die beiden Klicks als Doppelklick werten.</summary>
    MergedIntoDoubleClick,

    /// <summary>Mehr Tastendrücke als erwartet.</summary>
    ExtraClicks,
}
