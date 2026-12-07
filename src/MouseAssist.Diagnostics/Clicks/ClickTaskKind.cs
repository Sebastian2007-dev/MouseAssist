namespace MouseAssist.Diagnostics.Clicks;

/// <summary>Klickaufgaben der Testbatterie (TESTKONZEPT.md, Abschnitt 2).</summary>
public enum ClickTaskKind
{
    /// <summary>Ziel einmal mit links anklicken. Gegenaufgabe zu Drag: Klick darf keinen Drag auslösen.</summary>
    SingleClick,

    /// <summary>Ordner per Doppelklick öffnen. Windows muss die zwei Klicks als Doppelklick erkennen.</summary>
    DoubleClick,

    /// <summary>Zwei getrennte Einzelklicks. Gegenaufgabe zur Doppelklickhilfe: darf nicht als Doppelklick gelten.</summary>
    SeparateClicks,
}

public static class ClickTaskKindExtensions
{
    /// <summary>Anzahl der Tastendrücke, die die Aufgabe erwartet.</summary>
    public static int ExpectedPressCount(this ClickTaskKind kind) => kind switch
    {
        ClickTaskKind.SingleClick => 1,
        ClickTaskKind.DoubleClick or ClickTaskKind.SeparateClicks => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
