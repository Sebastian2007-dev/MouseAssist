using MouseAssist.Core.Settings;

namespace MouseAssist.Storage.Settings;

/// <summary>
/// Ändert native Mauseinstellungen nur mit vorheriger Sicherung des Originalzustands und stellt ihn vollständig wieder
/// her (SOFTWAREPLAN F03, BACKLOG W01–W03). Fehlermeldungen statt Ausnahmen, damit die Oberfläche bedienbar bleibt.
/// </summary>
public sealed class MouseSettingsService(IMouseSettingsAccess access, MouseSettingsBackupStore backup)
{
    public event EventHandler? Changed;

    /// <summary>MouseAssist hat Einstellungen geändert; Originalwerte liegen in der Sicherung.</summary>
    public bool HasBackup => backup.Load() is not null;

    public MouseSettings Read() => access.Read();

    /// <summary>Gesicherte Originalwerte; null, wenn MouseAssist nichts geändert hat.</summary>
    public MouseSettings? Original => backup.Load();

    /// <summary>
    /// Wechselt zwischen gesicherten Ständen, ohne die Sicherung zu verändern (A/B-Vergleich). Nur mit vorhandener
    /// Sicherung, damit ein Abbruch mitten im Vergleich jederzeit vollständig zurückgesetzt werden kann.
    /// </summary>
    /// <returns>Fehlermeldung oder null bei Erfolg.</returns>
    public string? SwitchTo(MouseSettings target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (backup.Load() is null)
        {
            return "Es gibt keine gesicherten Einstellungen.";
        }

        if (!access.Apply(target))
        {
            return "Windows hat nicht alle Werte übernommen.";
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return null;
    }

    /// <returns>Fehlermeldung oder null bei Erfolg.</returns>
    public string? Apply(MouseSettings target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var before = access.Read();
        if (!backup.SaveIfAbsent(before))
        {
            return "Die ursprünglichen Einstellungen konnten nicht gesichert werden. Es wurde nichts geändert.";
        }

        if (!access.Apply(target))
        {
            access.Apply(before);
            Changed?.Invoke(this, EventArgs.Empty);
            return "Windows hat nicht alle Werte übernommen. Die vorherigen Einstellungen wurden wieder gesetzt.";
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return null;
    }

    /// <summary>Setzt einen früheren Stand (z. B. vor der letzten Anpassungsrunde); entspricht er dem Original, entfällt die Sicherung.</summary>
    /// <returns>Fehlermeldung oder null bei Erfolg.</returns>
    public string? RevertTo(MouseSettings previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        if (backup.Load() == previous)
        {
            return Restore();
        }

        if (!access.Apply(previous))
        {
            return "Windows hat nicht alle vorherigen Werte übernommen.";
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return null;
    }

    /// <returns>Fehlermeldung oder null bei Erfolg.</returns>
    public string? Restore()
    {
        if (backup.Load() is not { } original)
        {
            return "Es gibt keine gesicherten Einstellungen.";
        }

        if (!access.Apply(original))
        {
            return "Windows hat nicht alle ursprünglichen Werte übernommen. Die Sicherung bleibt erhalten; bitte erneut versuchen.";
        }

        backup.Delete();
        Changed?.Invoke(this, EventArgs.Empty);
        return null;
    }
}
