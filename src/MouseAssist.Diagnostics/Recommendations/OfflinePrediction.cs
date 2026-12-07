using System.Globalization;
using MouseAssist.Diagnostics.Grading;
using MouseAssist.Diagnostics.Reporting;

namespace MouseAssist.Diagnostics.Recommendations;

/// <summary>
/// Vergleich gemessen → nachgerechnet (A11). Klicken/Ziehen/Dateien über die Note. Beim Zielen nur der Anteil sauberer
/// erster Bewegungen: Treffer hängen vom Nachkorrigieren ab, das die Nachrechnung nicht abbildet.
/// </summary>
/// <param name="Improvement">Positiv = besser (Notenpunkte bzw. Anteil), negativ = schlechter.</param>
public sealed record PredictionLine(string Text, double Improvement);

public static class OfflinePrediction
{
    /// <summary>Kleinere Änderungen gelten als gleich (0,2 Notenpunkte bzw. 2 Prozentpunkte).</summary>
    public static bool IsWorse(PredictionLine line) => line?.Improvement < -0.02;

    public static bool IsBetter(PredictionLine line) => line?.Improvement > 0.02;

    private static CultureInfo C => CultureInfo.CurrentCulture;

    /// <returns>null ohne auswertbare Versuche.</returns>
    public static PredictionLine? Describe(string testKey, IReadOnlyList<TrialResultRow> measured, IReadOnlyList<TrialResultRow> replayed)
    {
        ArgumentNullException.ThrowIfNull(measured);
        ArgumentNullException.ThrowIfNull(replayed);
        if (testKey == TestGrades.Aim)
        {
            return CleanRate(measured) is { } before && CleanRate(replayed) is { } after
                ? new PredictionLine(string.Format(C, "Zielen: saubere erste Bewegungen {0:P0} → {1:P0}", before, after), after - before)
                : null;
        }

        // Notenpunkte auf denselben Maßstab wie Anteile bringen: 0,1 Note ≈ 1 Prozentpunkt Erfolgsquote.
        return TestGrades.Grade(testKey, measured) is { } b && TestGrades.Grade(testKey, replayed) is { } a
            ? new PredictionLine(string.Format(C, "{0}: Note {1:0.0} → {2:0.0}", Name(testKey), b.Value, a.Value), (b.Value - a.Value) / 10)
            : null;
    }

    /// <summary>Anteil gewerteter Zielversuche ohne Overshoot, zu kurz und seitlich daneben.</summary>
    public static double? CleanRate(IEnumerable<TrialResultRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var aims = rows.Where(r => r.IsValid && r.Task == TaskKeys.Aim && r.Metrics.ContainsKey(MetricKeys.PrimaryEndAlongPx)).ToArray();
        if (aims.Length == 0)
        {
            return null;
        }

        var clean = aims.Count(r => !(r.Metrics.GetValueOrDefault(MetricKeys.Overshoot) > 0
            || r.Metrics.GetValueOrDefault(MetricKeys.Undershoot) > 0
            || r.Metrics.GetValueOrDefault(MetricKeys.LateralMiss) > 0));
        return (double)clean / aims.Length;
    }

    private static string Name(string testKey) => testKey switch
    {
        TestGrades.Clicks => "Klicken",
        TestGrades.Drag => "Ziehen",
        TestGrades.Explorer => "Dateien",
        _ => testKey,
    };
}
