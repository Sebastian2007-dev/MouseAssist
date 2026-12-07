using System.Diagnostics;
using System.IO;
using MouseAssist.Core.Assist;
using MouseAssist.Storage.Settings;
using MouseAssist.Windows.Settings;

namespace MouseAssist.App.Improvements;

/// <summary>
/// Steuert den Hintergrunddienst aus dem Test-Hub: Profil schreiben (der Dienst lädt es selbst neu), starten, beenden,
/// Autostart. Der Hub selbst installiert keinen Hook. Der Dienst läuft aus einer eigenen Kopie unter
/// %LOCALAPPDATA%\MouseAssist\agent (nie aus dem Hub-Ordner), damit er dort keine Dateien sperrt (Build, Update);
/// eine neue Version wird beim Start übernommen, ein laufender alter Dienst dafür beendet.
/// </summary>
internal sealed class AgentController(AssistProfileStore store)
{
    private readonly string _mutexName = AgentNames.Mutex;
    private readonly string _autostartName = AgentNames.Autostart;

    /// <summary>Dateien des Dienstes (Entwickler-Build, braucht installiertes .NET), die in die eigene Kopie gehören.</summary>
    private static readonly string[] FrameworkFiles =
    [
        AgentNames.Executable,
        "MouseAssist.Agent.dll",
        "MouseAssist.Agent.deps.json",
        "MouseAssist.Agent.runtimeconfig.json",
        "MouseAssist.Core.dll",
        "MouseAssist.Storage.dll",
        "MouseAssist.Windows.dll",
    ];

    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(5);

    private static string SourceDirectory => AppContext.BaseDirectory;

    /// <summary>
    /// Installierte Version: der Dienst ist eine einzelne, eigenständige EXE (V01, ohne MouseAssist.Agent.dll daneben);
    /// sonst die Dateien des Entwickler-Builds.
    /// </summary>
    private static string[] AgentFiles => File.Exists(Path.Combine(SourceDirectory, "MouseAssist.Agent.dll")) ? FrameworkFiles : [AgentNames.Executable];

    private static string DeployDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MouseAssist", "agent");

    private static string ExecutablePath => Path.Combine(DeployDirectory, AgentNames.Executable);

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
        var outdated = IsOutdated();
        if (IsRunning && !outdated)
        {
            return null;
        }

        if (outdated)
        {
            // Läuft noch eine alte Version (oder eine aus dem Hub-Ordner), zuerst beenden, dann ersetzen.
            if (IsRunning && !Stop())
            {
                return "Der laufende Hintergrunddienst ließ sich für das Update nicht beenden.";
            }

            if (Deploy() is { } deployError)
            {
                return deployError;
            }

            if (IsAutostartEnabled)
            {
                SetAutostart(true);
            }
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

    /// <summary>Deinstallation (V01): Anpassung aus, Dienst beenden, eigene Kopie löschen.</summary>
    public void Uninstall()
    {
        TurnOff();
        Stop();
        try
        {
            if (Directory.Exists(DeployDirectory))
            {
                Directory.Delete(DeployDirectory, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Bleibt liegen; ohne Autostart wird der Dienst nicht mehr gestartet.
        }
    }

    public void SetAutostart(bool enabled) => Autostart.Set(_autostartName, enabled ? ExecutablePath : null);

    /// <summary>Kopie fehlt oder weicht vom Stand neben dem Hub ab (Größe oder Änderungszeit).</summary>
    private static bool IsOutdated()
    {
        foreach (var name in AgentFiles)
        {
            var source = new FileInfo(Path.Combine(SourceDirectory, name));
            if (!source.Exists)
            {
                continue;
            }

            var target = new FileInfo(Path.Combine(DeployDirectory, name));
            if (!target.Exists || target.Length != source.Length || target.LastWriteTimeUtc != source.LastWriteTimeUtc)
            {
                return true;
            }
        }

        return false;
    }

    private static string? Deploy()
    {
        try
        {
            Directory.CreateDirectory(DeployDirectory);
            foreach (var name in AgentFiles)
            {
                var source = Path.Combine(SourceDirectory, name);
                if (!File.Exists(source))
                {
                    return "Datei des Hintergrunddienstes fehlt: " + source;
                }

                var target = Path.Combine(DeployDirectory, name);
                File.Copy(source, target, overwrite: true);
                File.SetLastWriteTimeUtc(target, File.GetLastWriteTimeUtc(source));
            }

            // Wechsel vom Entwickler-Build zur eigenständigen EXE: alte Begleitdateien entfernen.
            foreach (var name in FrameworkFiles.Except(AgentFiles))
            {
                File.Delete(Path.Combine(DeployDirectory, name));
            }

            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "Der Hintergrunddienst konnte nicht bereitgestellt werden: " + ex.Message;
        }
    }

    /// <summary>Stop-Ereignis setzen und warten, bis der Dienst seinen Mutex freigibt.</summary>
    private bool Stop()
    {
        if (EventWaitHandle.TryOpenExisting(AgentNames.StopEvent, out var stop))
        {
            using (stop)
            {
                stop.Set();
            }
        }

        var until = DateTime.UtcNow + StopTimeout;
        while (IsRunning && DateTime.UtcNow < until)
        {
            Thread.Sleep(100);
        }

        // Kurz warten, bis der Prozess seine Dateien freigegeben hat.
        Thread.Sleep(300);
        return !IsRunning;
    }

    private static bool Dispose(Mutex m)
    {
        m.Dispose();
        return true;
    }
}
