using System.Windows;
using System.Windows.Threading;
using MouseAssist.App.Improvements;
using MouseAssist.App.Support;
using MouseAssist.App.Theme;
using MouseAssist.Storage.Settings;
using MouseAssist.Storage.Support;
using MouseAssist.Windows.Settings;

namespace MouseAssist.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Abstürze als Bericht ablegen (V01); beim nächsten Start bietet die Startseite den Versand an.
        DispatcherUnhandledException += OnDispatcherException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                CrashLog.ForCurrentUser().Write(ex, "app", AppInfo.Version, DateTimeOffset.Now);
            }
        };

        if (e.Args.Contains("--uninstall", StringComparer.OrdinalIgnoreCase))
        {
            Uninstall();
            Shutdown(0);
            return;
        }

        var store = JsonAppSettingsStore.ForCurrentUser();
        var settings = store.Load();
        var theme = new ThemeManager(this, settings.Theme);

        var window = new MainWindow(theme, store, settings);
        MainWindow = window;
        window.Show();
    }

    /// <summary>
    /// Vom Installer beim Deinstallieren aufgerufen: Anpassung und Autostart aus, Dienst beenden, Windows-Originalwerte
    /// zurück. Messungen und Verlauf bleiben (löschen über „Alles zurücksetzen“).
    /// </summary>
    private static void Uninstall()
    {
        new AgentController(AssistProfileStore.ForCurrentUser()).Uninstall();
        var mouse = new MouseSettingsService(new NativeMouseSettings(), MouseSettingsBackupStore.ForCurrentUser());
        if (mouse.HasBackup)
        {
            mouse.Restore();
        }
    }

    private void OnDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        CrashLog.ForCurrentUser().Write(e.Exception, "app", AppInfo.Version, DateTimeOffset.Now);
        MessageBox.Show(
            "MouseAssist ist auf einen unerwarteten Fehler gestoßen und wird beendet.\n\nEin Absturzbericht wurde auf diesem Rechner gespeichert. Beim nächsten Start können Sie ihn an den Entwickler schicken.",
            "MouseAssist",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        Shutdown(1);
    }
}
