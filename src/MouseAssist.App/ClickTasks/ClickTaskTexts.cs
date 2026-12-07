using MouseAssist.Diagnostics.Clicks;

namespace MouseAssist.App.ClickTasks;

/// <summary>Verständliche deutsche Texte für Aufgaben und Ergebnisse.</summary>
internal static class ClickTaskTexts
{
    public static string Instruction(ClickTaskKind kind) => kind switch
    {
        ClickTaskKind.SingleClick => "Klicken Sie das blaue Ziel einmal mit der linken Maustaste an.",
        ClickTaskKind.DoubleClick => "Öffnen Sie den Ordner mit einem Doppelklick der linken Maustaste.",
        ClickTaskKind.SeparateClicks => "Klicken Sie das Blatt zweimal einzeln an – mit einer deutlichen Pause dazwischen, kein Doppelklick.",
        _ => string.Empty,
    };

    public static string TaskName(ClickTaskKind kind) => kind switch
    {
        ClickTaskKind.SingleClick => "Einzelklick",
        ClickTaskKind.DoubleClick => "Doppelklick",
        ClickTaskKind.SeparateClicks => "Getrennte Klicks",
        _ => kind.ToString(),
    };

    public static string Outcome(ClickTrialOutcome outcome) => outcome switch
    {
        ClickTrialOutcome.Success => "erfolgreich",
        ClickTrialOutcome.NoClick => "kein Klick",
        ClickTrialOutcome.WrongButton => "falsche Taste",
        ClickTrialOutcome.MissedTarget => "Ziel verfehlt",
        ClickTrialOutcome.PressNotReleased => "nicht losgelassen",
        ClickTrialOutcome.DragTriggered => "Ziehen ausgelöst",
        ClickTrialOutcome.ReleasedOutsideTarget => "außerhalb losgelassen",
        ClickTrialOutcome.MissingSecondClick => "zweiter Klick fehlt",
        ClickTrialOutcome.TooSlowForDoubleClick => "zu langsam für Doppelklick",
        ClickTrialOutcome.TooFarForDoubleClick => "zweiter Klick zu weit entfernt",
        ClickTrialOutcome.MergedIntoDoubleClick => "als Doppelklick erkannt",
        ClickTrialOutcome.ExtraClicks => "zusätzliche Klicks",
        _ => outcome.ToString(),
    };
}
