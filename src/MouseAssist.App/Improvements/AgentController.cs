using System.Diagnostics;
using System.IO;
using MouseAssist.Core.Assist;
using MouseAssist.Storage.Settings;
using MouseAssist.Windows.Settings;

namespace MouseAssist.App.Improvements;

/// <summary>
/// Steuert den Hintergrunddienst aus dem Test-Hub: Profil schreiben (der Dienst lädt es selbst neu), starten, beenden,
/// Autostart. Der Hub selbst installiert keinen Hook.
/// </summary>
internal sealed class AgentController(AssistProfileStore store)
{
    private readonly string _mutexName = AgentNames.Mutex;
    private readonly string _autostartName = AgentNames.Autostart;

    private static string ExecutablePath => Path.Combine(AppContext.BaseDirectory, AgentNames.Executable);

    public AssistProfile Profile => store.LoadProfile();

    public bool IsRunning => Mutex.TryOpenExisting(_mutexName, out var m) && Dispose(m);

    public AgentStatus? Status => IsRunning ? store.LoadStatus() : null;

    public bool IsAutostartEnabled => Autostart.IsEnabled(_autostartName);

    /// <summary>Profil speichern und den Dienst bei Bedarf starten.</summary>
    /// <returns>Fehlermeldung oder null.</returns>
    public string? Activate(AssistProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!store.SaveProfile(profile))
        {
            return "Das Profil konnte nicht gespeichert werden.";
        }

        return profile.IsActive ? EnsureRunning() : null;
    }

    /// <summary>Startet den Dienst, wenn ein aktives Profil vorliegt (z. B. beim Start des Hubs).</summary>
    public string? EnsureRunning()
    {
        if (IsRunning)
        {
            return null;
        }

        if (!File.Exists(ExecutablePath))
        {
            return "Der Hintergrunddienst wurde nicht gefunden: " + ExecutablePath;
        }

        try
        {
            using var _ = Process.Start(new ProcessStartInfo(ExecutablePath) { UseShellExecute = false });
            return null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return "Der Hintergrunddienst konnte nicht gestartet werden: " + ex.Message;
        }
    }

    /// <summary>Anpassung vollständig aus: Profil aus, Dienst beenden, Autostart entfernen.</summary>
    public void TurnOff()
    {
        store.SaveProfile(AssistProfile.Off);
        SetAutostart(false);
        if (EventWaitHandle.TryOpenExisting(AgentNames.StopEvent, out var stop))
        {
            using (stop)
            {
                stop.Set();
            }
        }
    }

    public void SetAutostart(bool enabled) => Autostart.Set(_autostartName, enabled ? ExecutablePath : null);

    private static bool Dispose(Mutex m)
    {
        m.Dispose();
        return true;
    }
}
