using System.Windows;
using Microsoft.Win32;
using MouseAssist.Storage.Settings;

namespace MouseAssist.App.Theme;

/// <summary>
/// Schaltet die Farbpalette (Light.xaml/Dark.xaml) zur Laufzeit um. „System“ folgt der Windows-Einstellung
/// „Standard-App-Modus“ und reagiert auf deren Änderung.
/// </summary>
internal sealed class ThemeManager
{
    private static readonly Uri LightUri = new("pack://application:,,,/Theme/Light.xaml");
    private static readonly Uri DarkUri = new("pack://application:,,,/Theme/Dark.xaml");

    private readonly ResourceDictionary _palette = new();
    private ThemePreference _preference;

    public ThemeManager(Application application, ThemePreference preference)
    {
        application.Resources.MergedDictionaries.Insert(0, _palette);
        _preference = preference;
        Apply();
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General && _preference == ThemePreference.System)
            {
                application.Dispatcher.BeginInvoke(Apply);
            }
        };
    }

    public event EventHandler? Changed;

    public ThemePreference Preference
    {
        get => _preference;
        set
        {
            _preference = value;
            Apply();
        }
    }

    public bool IsDark { get; private set; }

    /// <summary>Wechselt auf das jeweils andere Theme (fest, nicht mehr „System“).</summary>
    public void Toggle() => Preference = IsDark ? ThemePreference.Light : ThemePreference.Dark;

    private static bool SystemUsesDarkApps()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
    }

    private void Apply()
    {
        IsDark = _preference switch
        {
            ThemePreference.Dark => true,
            ThemePreference.Light => false,
            _ => SystemUsesDarkApps(),
        };

        _palette.Source = IsDark ? DarkUri : LightUri;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
