using Microsoft.Win32;

namespace MouseAssist.Windows.Settings;

/// <summary>Autostart des aktuellen Benutzers (HKCU\...\Run, keine Adminrechte).</summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool IsEnabled(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(name) is not null;
    }

    /// <param name="executable">Vollständiger Pfad; null entfernt den Eintrag.</param>
    public static void Set(string name, string? executable)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (executable is null)
        {
            key.DeleteValue(name, throwOnMissingValue: false);
        }
        else
        {
            key.SetValue(name, $"\"{executable}\"");
        }
    }
}
