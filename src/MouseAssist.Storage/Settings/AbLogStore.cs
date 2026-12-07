using System.Text.Json;

namespace MouseAssist.Storage.Settings;

/// <summary>Ein Test eines A/B-Durchgangs: Note ohne (A) und mit Anpassung (B).</summary>
/// <param name="Order">„AB“ oder „BA“.</param>
public sealed record AbLogEntry(DateTimeOffset Date, string Order, string Test, double? GradeA, double? GradeB, string Changes);

/// <summary>
/// Lokales Protokoll der A/B-Durchgänge (A07), eine JSON-Zeile je Test, für den Vergleich über mehrere Tage.
/// Keine Rohdaten, keine Namen. Standard: %LOCALAPPDATA%\MouseAssist\ab-log.jsonl.
/// </summary>
public sealed class AbLogStore(string path)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    public static AbLogStore Default { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MouseAssist", "ab-log.jsonl"));

    public string FilePath => path;

    /// <returns>false, wenn nicht geschrieben werden konnte (Vergleich läuft trotzdem weiter).</returns>
    public bool Append(IEnumerable<AbLogEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.AppendAllLines(path, entries.Select(e => JsonSerializer.Serialize(e, Options)));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <returns>false, wenn die Datei nicht gelöscht werden konnte.</returns>
    public bool Delete()
    {
        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public IReadOnlyList<AbLogEntry> Load()
    {
        try
        {
            return File.Exists(path)
                ? File.ReadAllLines(path).Where(l => l.Length > 0).Select(l => JsonSerializer.Deserialize<AbLogEntry>(l, Options)).OfType<AbLogEntry>().ToArray()
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }
}
