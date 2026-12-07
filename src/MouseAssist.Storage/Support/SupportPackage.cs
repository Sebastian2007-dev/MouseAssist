using System.IO.Compression;
using System.Text;

namespace MouseAssist.Storage.Support;

/// <summary>Ein Eintrag im Paket: Text oder eine vorhandene Datei (fehlende Dateien entfallen).</summary>
public sealed record SupportEntry(string Name, string? Text = null, string? FilePath = null);

/// <summary>
/// Paket für Rückmeldungen an den Entwickler (V01): eine ZIP-Datei mit genau den gezeigten Einträgen. Wird nie
/// automatisch verschickt; der Versand geht vom Nutzer aus (Mailprogramm oder Webmail).
/// </summary>
public static class SupportPackage
{
    /// <returns>Namen der tatsächlich aufgenommenen Einträge.</returns>
    public static IReadOnlyList<string> Create(string zipPath, IEnumerable<SupportEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        Directory.CreateDirectory(Path.GetDirectoryName(zipPath)!);
        var written = new List<string>();
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            foreach (var e in entries)
            {
                if (e.Text is { } text)
                {
                    using var w = new StreamWriter(zip.CreateEntry(e.Name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false));
                    w.Write(text);
                }
                else if (e.FilePath is { } path && File.Exists(path))
                {
                    try
                    {
                        // Geteilt lesen: der Dienst kann seine Statusdatei gerade schreiben.
                        using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        using var target = zip.CreateEntry(e.Name, CompressionLevel.Optimal).Open();
                        source.CopyTo(target);
                    }
                    catch (IOException)
                    {
                        continue;
                    }
                }
                else
                {
                    continue;
                }

                written.Add(e.Name);
            }
        }

        return written;
    }

    /// <summary>Nur die neuesten <paramref name="keep"/> Pakete im Ordner behalten.</summary>
    public static void Prune(string folder, int keep)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var old in Directory.GetFiles(folder, "*.zip").OrderByDescending(f => f, StringComparer.Ordinal).Skip(keep))
        {
            try
            {
                File.Delete(old);
            }
            catch (IOException)
            {
                // Wird beim nächsten Mal versucht.
            }
        }
    }
}
