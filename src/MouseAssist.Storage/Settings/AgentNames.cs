namespace MouseAssist.Storage.Settings;

/// <summary>Gemeinsame Namen von Test-Hub und Hintergrunddienst (nur Sitzung des aktuellen Benutzers).</summary>
public static class AgentNames
{
    /// <summary>Mutex: genau eine Instanz; existiert, solange der Dienst läuft.</summary>
    public const string Mutex = @"Local\MouseAssist.Agent";

    /// <summary>Ereignis, mit dem der Hub den Dienst sauber beendet.</summary>
    public const string StopEvent = @"Local\MouseAssist.Agent.Stop";

    /// <summary>Name des Autostart-Eintrags.</summary>
    public const string Autostart = "MouseAssistAgent";

    public const string Executable = "MouseAssist.Agent.exe";
}
