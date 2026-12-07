using System.Text.Json;

namespace MouseAssist.Storage.Profiles;

public enum ProfileLoadState
{
    Missing,
    Loaded,

    /// <summary>Beschädigt: wird beim nächsten Speichern ersetzt (die Datei wird vorher als .bak gesichert).</summary>
    Corrupt,

    /// <summary>Von einer neueren Version geschrieben: wird nicht überschrieben.</summary>
    NewerVersion,
}

/// <summary>
/// Speichert das <see cref="UserProfile"/> als JSON (%LOCALAPPDATA%\MouseAssist\profile.json). Atomar schreiben,
/// Fehler melden statt werfen; ältere Versionen werden beim Laden migriert, neuere nie überschrieben.
/// </summary>
public sealed class UserProfileStore(string path)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string FilePath => path;

    public ProfileLoadState LastState { get; private set; } = ProfileLoadState.Missing;

    public static UserProfileStore ForCurrentUser() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MouseAssist", "profile.json"));

    /// <returns>null, wenn keines vorhanden oder lesbar ist (<see cref="LastState"/> sagt warum).</returns>
    public UserProfile? Load()
    {
        try
        {
            if (!File.Exists(path))
            {
                LastState = ProfileLoadState.Missing;
                return null;
            }

            var profile = JsonSerializer.Deserialize<UserProfile>(File.ReadAllText(path), Options);
            if (profile is null)
            {
                LastState = ProfileLoadState.Corrupt;
                return null;
            }

            if (profile.Version > UserProfile.CurrentVersion)
            {
                LastState = ProfileLoadState.NewerVersion;
                return null;
            }

            LastState = ProfileLoadState.Loaded;
            return Migrate(profile);
        }
        catch (JsonException)
        {
            LastState = ProfileLoadState.Corrupt;
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LastState = ProfileLoadState.Corrupt;
            return null;
        }
    }

    /// <returns>false, wenn nicht gespeichert wurde (Fehler oder Datei einer neueren Version).</returns>
    public bool Save(UserProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (LastState == ProfileLoadState.NewerVersion)
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (LastState == ProfileLoadState.Corrupt && File.Exists(path))
            {
                File.Copy(path, path + ".bak", overwrite: true);
            }

            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(profile with { Version = UserProfile.CurrentVersion }, Options));
            File.Move(temp, path, overwrite: true);
            LastState = ProfileLoadState.Loaded;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Reset: Profil mit Verlauf und Messungen löschen.</summary>
    public bool Delete()
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            LastState = ProfileLoadState.Missing;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Platz für künftige Formatänderungen (Version 1 ist die erste).</summary>
    private static UserProfile Migrate(UserProfile profile) => profile;
}
