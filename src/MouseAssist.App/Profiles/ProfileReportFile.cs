using System.Globalization;
using System.IO;
using System.Text;

namespace MouseAssist.App.Profiles;

/// <summary>Speichert den Vergleichsbericht (<see cref="Storage.Profiles.ProfileReport"/>) in einen gewählten Ordner.</summary>
internal static class ProfileReportFile
{
    /// <returns>Pfad der Datei oder null bei Fehler.</returns>
    public static string? Write(string folder, string markdown)
    {
        try
        {
            var path = Path.Combine(folder, string.Format(CultureInfo.InvariantCulture, "mouseassist-vergleich-{0:yyyyMMdd-HHmm}.md", DateTime.Now));
            File.WriteAllText(path, markdown, new UTF8Encoding(false));
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
