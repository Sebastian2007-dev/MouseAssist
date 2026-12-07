using System.Globalization;

namespace MouseAssist.Storage.Support;

/// <summary>
/// Absturzberichte (V01) als Textdateien unter %LOCALAPPDATA%\MouseAssist\crashes. Nur Fehlertyp, Meldung, Stack und
/// Versionen; Benutzerpfad und -name werden ersetzt. Neue Berichte liegen direkt im Ordner, bereits gezeigte unter
/// „gesehen“. Schreibfehler werden verschluckt (ein Absturzbericht darf keinen zweiten Fehler auslösen).
/// </summary>
public sealed class CrashLog(string directory)
{
    public const int MaxKept = 20;

    private const string SeenFolder = "gesehen";

    public string Directory => directory;

    public static CrashLog ForCurrentUser() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MouseAssist", "crashes"));

    /// <param name="source">„app“ oder „agent“.</param>
    /// <returns>Pfad oder null.</returns>
    public string? Write(Exception exception, string source, string version, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(exception);
        try
        {
            System.IO.Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, string.Format(CultureInfo.InvariantCulture, "absturz-{0:yyyyMMdd-HHmmss-fff}-{1}.txt", now, source));
            var text = string.Join(
                Environment.NewLine,
                "MouseAssist-Absturzbericht",
                "Zeit: " + now.ToString("O", CultureInfo.InvariantCulture),
                "Teil: " + source,
                "Version: " + version,
                "Windows: " + Environment.OSVersion.VersionString,
                ".NET: " + Environment.Version,
                string.Empty,
                Redact(exception.ToString()));
            File.WriteAllText(path, text);
            Trim();
            return path;
        }
#pragma warning disable CA1031 // Beim Absturz darf das Protokoll keinen weiteren Fehler auslösen.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
    }

    /// <summary>Noch nicht gezeigte Berichte, neueste zuletzt.</summary>
    public IReadOnlyList<string> Pending() => Files(directory);

    /// <summary>Alle Berichte (neu und gesehen) der letzten <paramref name="days"/> Tage.</summary>
    public IReadOnlyList<string> Recent(int days, DateTimeOffset now) =>
        [.. Files(directory).Concat(Files(Path.Combine(directory, SeenFolder)))
            .Where(f => File.GetLastWriteTimeUtc(f) >= now.UtcDateTime.AddDays(-days))
            .OrderBy(File.GetLastWriteTimeUtc)];

    /// <summary>Neue Berichte als gesehen markieren (nicht löschen, sie können später noch mitgeschickt werden).</summary>
    public void MarkSeen()
    {
        try
        {
            var seen = Path.Combine(directory, SeenFolder);
            System.IO.Directory.CreateDirectory(seen);
            foreach (var file in Files(directory))
            {
                File.Move(file, Path.Combine(seen, Path.GetFileName(file)), overwrite: true);
            }

            Trim();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Bleibt dann eben neu.
        }
    }

    /// <summary>Ersetzt Benutzerordner und -namen, damit keine persönlichen Pfade im Bericht stehen.</summary>
    public static string Redact(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (profile.Length > 0)
        {
            text = text.Replace(profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        }

        var user = Environment.UserName;
        return user.Length >= 3 ? text.Replace(user, "%USERNAME%", StringComparison.OrdinalIgnoreCase) : text;
    }

    private void Trim()
    {
        var seen = Files(Path.Combine(directory, SeenFolder));
        foreach (var old in seen.Take(Math.Max(0, seen.Count - MaxKept)))
        {
            File.Delete(old);
        }
    }

    private static List<string> Files(string folder) =>
        System.IO.Directory.Exists(folder)
            ? [.. System.IO.Directory.GetFiles(folder, "absturz-*.txt").OrderBy(f => f, StringComparer.Ordinal)]
            : [];
}
