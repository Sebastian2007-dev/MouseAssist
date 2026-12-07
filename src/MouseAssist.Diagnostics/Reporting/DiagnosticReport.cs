using MouseAssist.Core.Input;
using MouseAssist.Diagnostics.Statistics;

namespace MouseAssist.Diagnostics.Reporting;

/// <summary>
/// Angaben zum Pilotlauf (TESTKONZEPT.md, Abschnitt 1 und 6). Alles freiwillig; keine Namen oder Diagnosen eintragen,
/// nur eine pseudonyme Test-ID.
/// </summary>
public sealed record PilotInfo
{
    public string TestId { get; init; } = string.Empty;

    /// <summary>Bedingung, z. B. „A“ (bestehende Einstellungen) oder „B“.</summary>
    public string Condition { get; init; } = "A";

    public string MouseDevice { get; init; } = string.Empty;

    public string DisplaySetup { get; init; } = string.Empty;

    public string DominantHand { get; init; } = string.Empty;

    /// <summary>Subjektive Schwierigkeiten in eigenen Worten.</summary>
    public string ReportedDifficulties { get; init; } = string.Empty;

    /// <summary>Subjektive Anstrengung 1 (sehr gering) bis 5 (sehr hoch).</summary>
    public int? Effort { get; init; }

    /// <summary>Zufriedenheit 1 (sehr unzufrieden) bis 5 (sehr zufrieden).</summary>
    public int? Satisfaction { get; init; }

    public string Notes { get; init; } = string.Empty;
}

/// <summary>Technischer Kontext der Messung; Pixelwerte sind physische Pixel.</summary>
/// <param name="DpiScale">Skalierung des Testfensters (1,0 = 96 DPI).</param>
/// <param name="PointerSpeed">Windows-Zeigergeschwindigkeit 1–20 (Standard 10).</param>
/// <param name="EnhancePointerPrecision">„Zeigerbeschleunigung verbessern“ aktiv.</param>
public sealed record ReportEnvironment(
    string OsVersion,
    GestureThresholds Thresholds,
    double DpiScale,
    int MonitorCount,
    ScreenRect VirtualScreen,
    int? PointerSpeed,
    bool? EnhancePointerPrecision,
    bool? ButtonsSwapped);

/// <summary>Eine durchgeführte Aufgabenbatterie.</summary>
/// <param name="TaskGroup">„clicks“, „drag“ oder „explorer“.</param>
public sealed record SessionReport(string TaskGroup, int Seed, string State, int PlannedTrials, IReadOnlyList<TrialResultRow> Trials);

/// <summary>Kennzahlen je Aufgabe über gültige Versuche (ohne Übung, ohne Übersprungene).</summary>
/// <param name="Metrics">Verteilungen je Messwert über alle gültigen Versuche, unabhängig vom Ergebnis.</param>
public sealed record TaskStatistics(
    string Task,
    int ValidTrials,
    int SkippedTrials,
    int PracticeTrials,
    int Successes,
    IReadOnlyDictionary<string, int> ErrorCounts,
    IReadOnlyDictionary<string, Distribution> Metrics,
    Distribution? SuccessDurationMs)
{
    /// <summary>Fehlerquote = fehlerhafte / gültige Versuche; null ohne gültige Versuche.</summary>
    public double? ErrorRate => ValidTrials == 0 ? null : (double)(ValidTrials - Successes) / ValidTrials;

    public int Errors => ValidTrials - Successes;

    public static IReadOnlyList<TaskStatistics> Compute(IEnumerable<TrialResultRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return rows
            .GroupBy(r => r.Task)
            .OrderBy(g => Order(g.Key))
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var valid = g.Where(r => r.IsValid).ToArray();
                var metrics = valid
                    .SelectMany(r => r.Metrics)
                    .GroupBy(m => m.Key)
                    .OrderBy(m => m.Key, StringComparer.Ordinal)
                    .ToDictionary(m => m.Key, m => Distribution.Of(m.Select(x => x.Value))!);

                return new TaskStatistics(
                    g.Key,
                    valid.Length,
                    g.Count(r => !r.IsPractice && r.Skipped),
                    g.Count(r => r.IsPractice),
                    valid.Count(r => r.IsSuccess == true),
                    valid.Where(r => r.IsSuccess == false && r.Outcome is not null)
                        .GroupBy(r => r.Outcome!)
                        .OrderByDescending(o => o.Count())
                        .ToDictionary(o => o.Key, o => o.Count()),
                    metrics,
                    Distribution.Of(valid.Where(r => r.IsSuccess == true).Select(r => r.Duration.TotalMilliseconds)));
            })
            .ToArray();

        static int Order(string task)
        {
            var index = TaskKeys.All.ToList().IndexOf(task);
            return index < 0 ? int.MaxValue : index;
        }
    }
}

/// <summary>Gesamtbericht einer Diagnosesitzung für Export und Baseline-Dokumentation.</summary>
/// <param name="CreatedAt">Wanduhrzeit nur zur Dokumentation; Messungen selbst nutzen monotone Zeit.</param>
public sealed record DiagnosticReport(
    DateTimeOffset CreatedAt,
    string AppVersion,
    PilotInfo Pilot,
    ReportEnvironment Environment,
    IReadOnlyList<SessionReport> Sessions)
{
    /// <summary>Version des Exportformats; bei inkompatiblen Änderungen erhöhen.</summary>
    /// <remarks>2: Overshoot/zu kurz/seitlich mit abstandsabhängiger Toleranz; Fitts-Schwierigkeit und Durchsatz.</remarks>
    public const int SchemaVersion = 2;

    public IReadOnlyList<TaskStatistics> Statistics { get; } = TaskStatistics.Compute(Sessions.SelectMany(s => s.Trials));
}
