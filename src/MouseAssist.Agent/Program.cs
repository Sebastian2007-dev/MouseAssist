using System.Reflection;
using MouseAssist.Storage.Settings;
using MouseAssist.Storage.Support;
using MouseAssist.Windows.Assist;

namespace MouseAssist.Agent;

/// <summary>
/// Hintergrunddienst (A08): ohne Fenster, eine Instanz je Benutzersitzung, startet per Autostart. Lädt nur das im
/// Test-Hub bestätigte Profil (assist-profile.json) und lädt es bei Änderung neu. Strg+Alt+Umschalt+M schaltet
/// Pause/Weiter (Ton als Rückmeldung). Der Hub beendet den Dienst über ein benanntes Ereignis.
/// </summary>
internal static class Program
{
    private static int Main()
    {
        // Absturzbericht (V01); der Hook endet mit dem Prozess, Tasten werden nie zurückgehalten.
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                CrashLog.ForCurrentUser().Write(ex, "agent", Version, DateTimeOffset.Now);
            }
        };

        return Run();
    }

    private static string Version =>
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "unbekannt";

    private static int Run()
    {
        using var mutex = new Mutex(initiallyOwned: true, AgentNames.Mutex, out var created);
        if (!created)
        {
            return 0;
        }

        var store = AssistProfileStore.ForCurrentUser();
        Directory.CreateDirectory(store.Directory);
        using var stop = new EventWaitHandle(false, EventResetMode.AutoReset, AgentNames.StopEvent);
        using var hook = new AssistHook(Environment.GetEnvironmentVariable("MOUSEASSIST_AGENT_SHAPE_INJECTED") == "1");
        var loop = new MessageLoop();
        var status = new StatusWriter(store, hook);

        hook.SetProfile(store.LoadProfile());
        hook.Install();
        var hotkey = MessageLoop.RegisterEmergencyHotkey();

        using var watcher = new FileSystemWatcher(store.Directory, Path.GetFileName(store.ProfilePath))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.CreationTime,
        };
        void Reload(object? sender, FileSystemEventArgs e) => hook.SetProfile(store.LoadProfile());
        watcher.Changed += Reload;
        watcher.Created += Reload;
        watcher.Renamed += (s, e) => Reload(s, e);
        watcher.Deleted += Reload;
        watcher.EnableRaisingEvents = true;

        var monitor = new Thread(() =>
        {
            while (!stop.WaitOne(500))
            {
                status.Update(hotkey);
            }

            loop.Quit();
        })
        { IsBackground = true, Name = "MouseAssist.Agent.Monitor" };
        monitor.Start();

        try
        {
            loop.Run(() =>
            {
                hook.IsPaused = !hook.IsPaused;
                MessageLoop.Beep(warning: hook.IsPaused);
                status.Update(hotkey);
            });
        }
        finally
        {
            MessageLoop.UnregisterEmergencyHotkey();
            hook.Dispose();
            store.SaveStatus(new AgentStatus(AgentState.Idle, "beendet"));
        }

        return 0;
    }

    /// <summary>Schreibt den Zustand nur bei Änderung (nie aus dem Hook heraus).</summary>
    private sealed class StatusWriter(AssistProfileStore store, AssistHook hook)
    {
        private AgentStatus? _last;

        public void Update(bool hotkey)
        {
            var status = hook.HasFailed
                ? new AgentStatus(AgentState.Failed, "Abgeschaltet: " + hook.FailureReason)
                : hook.IsPaused
                    ? new AgentStatus(AgentState.Paused, "Pausiert (Strg+Alt+Umschalt+M)")
                    : hook.IsActive
                        ? new AgentStatus(AgentState.Active, hotkey ? "Aktiv" : "Aktiv – Hotkey Strg+Alt+Umschalt+M ist belegt")
                        : new AgentStatus(AgentState.Idle, "Läuft, kein aktives Profil");
            if (status != _last && store.SaveStatus(status))
            {
                _last = status;
            }
        }
    }
}
