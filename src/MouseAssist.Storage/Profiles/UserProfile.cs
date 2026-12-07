namespace MouseAssist.Storage.Profiles;

/// <summary>
/// Gerätebezug des Profils (P04): gehashte Namen der Zeigegeräte (keine Klartextnamen) und Bildschirmskalierung.
/// Messwerte in Pixeln gelten nur für diesen Kontext.
/// </summary>
/// <param name="Devices">Kurz-Hashes der Raw-Input-Gerätenamen, sortiert.</param>
/// <param name="DpiScale">System-DPI / 96.</param>
public sealed record DeviceContext(IReadOnlyList<string> Devices, double DpiScale)
{
    public bool SameDevices(DeviceContext other) =>
        other is not null && Devices.Order(StringComparer.Ordinal).SequenceEqual(other.Devices.Order(StringComparer.Ordinal), StringComparer.Ordinal);

    public bool SameScale(DeviceContext other) => other is not null && Math.Abs(DpiScale - other.DpiScale) < 0.01;
}

/// <summary>Eine gewertete Versuchszeile ohne Rohereignisse (für Vorschläge nach einem Neustart).</summary>
public sealed record StoredRow(
    string Task,
    int TrialIndex,
    bool IsPractice,
    bool Skipped,
    string? Outcome,
    bool? IsSuccess,
    double DurationMs,
    IReadOnlyDictionary<string, double> Conditions,
    IReadOnlyDictionary<string, double> Metrics);

/// <summary>Letzte Sitzung eines Tests.</summary>
public sealed record StoredSession(string TestKey, DateTimeOffset Recorded, int Seed, string State, int TotalTrials, IReadOnlyList<StoredRow> Rows);

/// <summary>Note eines Tests vorher/nachher (bzw. ohne/mit).</summary>
public sealed record GradeChange(string Test, double? Before, double? After);

/// <summary>Ein Eintrag im Verlauf: was geändert, behalten, zurückgenommen oder verglichen wurde (P03).</summary>
/// <param name="Kind">Kurzer Typ, z. B. „Nachtest“, „A/B-Vergleich“, „Behalten“, „Zurückgesetzt“.</param>
public sealed record HistoryEntry(DateTimeOffset Date, string Kind, IReadOnlyList<string> Changes, IReadOnlyList<GradeChange> Grades);

/// <summary>
/// Lokales, versioniertes Profil (P01): Gerätekontext, letzte Messungen je Test und Verlauf. Die aktiven Einstellungen
/// selbst liegen in der Windows-Sicherung und im Dienstprofil; dieses Profil beschreibt, worauf sie beruhen.
/// Keine Namen, Fenstertitel oder Rohereignisse.
/// </summary>
public sealed record UserProfile
{
    public const int CurrentVersion = 1;

    /// <summary>Längster Verlauf; ältere Einträge entfallen.</summary>
    public const int MaxHistory = 200;

    public int Version { get; init; } = CurrentVersion;

    public DateTimeOffset Created { get; init; }

    public DateTimeOffset Updated { get; init; }

    /// <summary>Kontext der letzten Kalibrierung; null bis zur ersten Messung.</summary>
    public DeviceContext? Device { get; init; }

    public IReadOnlyList<StoredSession> Sessions { get; init; } = [];

    public IReadOnlyList<HistoryEntry> History { get; init; } = [];

    public static UserProfile New(DateTimeOffset now) => new() { Created = now, Updated = now };

    public UserProfile WithSession(StoredSession session, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(session);
        return this with { Sessions = [.. Sessions.Where(s => s.TestKey != session.TestKey), session], Updated = now };
    }

    public UserProfile WithHistory(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return this with { History = [.. History.Skip(Math.Max(0, History.Count + 1 - MaxHistory)), entry], Updated = entry.Date };
    }
}
