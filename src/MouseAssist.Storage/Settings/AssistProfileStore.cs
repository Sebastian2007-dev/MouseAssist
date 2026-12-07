using System.Text.Json;
using System.Text.Json.Serialization;
using MouseAssist.Core.Assist;

namespace MouseAssist.Storage.Settings;

/// <summary>Zustand des Hintergrunddienstes, vom Dienst geschrieben, vom Test-Hub gelesen.</summary>
public enum AgentState
{
    /// <summary>Läuft, filtert nichts (kein aktives Profil).</summary>
    Idle,

    /// <summary>Profil aktiv, Bewegungen werden angepasst.</summary>
    Active,

    /// <summary>Per Hotkey pausiert.</summary>
    Paused,

    /// <summary>Nach einem Fehler oder zu langsamer Verarbeitung abgeschaltet (fail-open).</summary>
    Failed,
}

public sealed record AgentStatus(AgentState State, string Message);

/// <summary>
/// Dateien zwischen Test-Hub und Hintergrunddienst in %LOCALAPPDATA%\MouseAssist: assist-profile.json (Hub schreibt,
/// Dienst liest und lädt bei Änderung neu) und agent-status.json (umgekehrt). Lesefehler ergeben „aus“.
/// </summary>
public sealed class AssistProfileStore(string directory)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public string Directory { get; } = directory;

    public string ProfilePath => Path.Combine(Directory, "assist-profile.json");

    public string StatusPath => Path.Combine(Directory, "agent-status.json");

    public static AssistProfileStore ForCurrentUser() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MouseAssist"));

    public AssistProfile LoadProfile() => Read<AssistProfile>(ProfilePath) ?? AssistProfile.Off;

    public bool SaveProfile(AssistProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return Write(ProfilePath, profile);
    }

    public AgentStatus? LoadStatus() => Read<AgentStatus>(StatusPath);

    public bool SaveStatus(AgentStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        return Write(StatusPath, status);
    }

    private static T? Read<T>(string path)
        where T : class
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private bool Write<T>(string path, T value)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(value, Options));
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
