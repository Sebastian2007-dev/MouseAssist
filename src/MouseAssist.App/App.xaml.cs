using System.Windows;
using MouseAssist.App.Theme;
using MouseAssist.Storage.Settings;

namespace MouseAssist.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var store = JsonAppSettingsStore.ForCurrentUser();
        var settings = store.Load();
        var theme = new ThemeManager(this, settings.Theme);

        var window = new MainWindow(theme, store, settings);
        MainWindow = window;
        window.Show();
    }
}
