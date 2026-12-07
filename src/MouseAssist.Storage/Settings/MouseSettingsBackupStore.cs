using System.Text.Json;
using MouseAssist.Core.Settings;

namespace MouseAssist.Storage.Settings;

/// <summary>
/// Sichert die ursprünglichen Mauseinstellungen vor der ersten Änderung durch MouseAssist. Eine vorhandene Sicherung wird
/// nie überschrieben, damit auch nach mehreren Änderungen (oder einem Absturz) der Zustand vor MouseAssist
/// wiederhergestellt werden kann. Nach der Wiederherstellung wird sie gelöscht.
/// </summary>
public sealed class MouseSettingsBackupStore(string path)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string Path { get; } = path;

    /// <summary>Standardort: %LOCALAPPDATA%\MouseAssist\mouse-backup.json.</summary>
    public static MouseSettingsBackupStore ForCurrentUser() =>
        new(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MouseAssist", "mouse-backup.json"));

    public bool Exists => File.Exists(Path);

    /// <summary>Gesicherte Originalwerte; null ohne (lesbare) Sicherung.</summary>
    public MouseSettings? Load()
    {
        try
        {
            return File.Exists(Path) ? JsonSerializer.Deserialize<MouseSettings>(File.ReadAllText(Path)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Schreibt <paramref name="original"/>, falls noch keine Sicherung existiert.</summary>
    /// <returns>false, wenn keine Sicherung vorhanden ist und auch keine geschrieben werden konnte.</returns>
    public bool SaveIfAbsent(MouseSettings original)
    {
        ArgumentNullException.ThrowIfNull(original);
        if (Load() is not null)
        {
            return true;
        }

        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            var temp = Path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(original, Options));
            File.Move(temp, Path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void Delete()
    {
        try
        {
            File.Delete(Path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
