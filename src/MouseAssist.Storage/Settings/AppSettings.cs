using System.Text.Json;
using System.Text.Json.Serialization;

namespace MouseAssist.Storage.Settings;

public enum ThemePreference
{
    /// <summary>Folgt der Windows-Einstellung für Apps.</summary>
    System,
    Light,
    Dark,
}

/// <summary>Oberflächeneinstellungen. Enthält keine Messdaten und keine personenbezogenen Angaben.</summary>
public sealed record AppSettings
{
    public ThemePreference Theme { get; init; } = ThemePreference.System;

    /// <summary>Einführung wurde einmal gezeigt; danach startet die App auf der Startseite.</summary>
    public bool IntroCompleted { get; init; }
}

/// <summary>
/// Speichert <see cref="AppSettings"/> als JSON. Fehlende oder beschädigte Dateien ergeben Standardwerte, damit die App
/// immer startet; Schreibfehler werden gemeldet, aber nicht geworfen.
/// </summary>
public sealed class JsonAppSettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public string Path { get; } = path;

    /// <summary>Standardort: %LOCALAPPDATA%\MouseAssist\settings.json.</summary>
    public static JsonAppSettingsStore ForCurrentUser() =>
        new(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MouseAssist", "settings.json"));

    public AppSettings Load()
    {
        try
        {
            return File.Exists(Path) ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(Path), Options) ?? new AppSettings() : new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new AppSettings();
        }
    }

    /// <returns>false, wenn nicht gespeichert werden konnte.</returns>
    public bool Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            var temp = Path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
            File.Move(temp, Path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
