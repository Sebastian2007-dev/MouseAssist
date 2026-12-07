using MouseAssist.Diagnostics.Reporting;

namespace MouseAssist.Diagnostics.Grading;

/// <summary>Teilnote mit Begründung, z. B. „Doppelklick 95 %“.</summary>
public sealed record GradePart(string Label, double Rate, double Grade);

/// <summary>Note 1,0–6,0 (Schulnoten) mit den Teilnoten, aus denen sie gemittelt wurde.</summary>
public sealed record TestGrade(double Value, IReadOnlyList<GradePart> Parts)
{
    /// <summary>Wort zur gerundeten Note.</summary>
    public string Word => Math.Round(Value, MidpointRounding.AwayFromZero) switch
    {
        <= 1 => "sehr gut",
        2 => "gut",
        3 => "befriedigend",
        4 => "ausreichend",
        5 => "mangelhaft",
        _ => "ungenügend",
    };
}

/// <summary>
/// Vorläufige Notenvergabe ohne Vergleichswerte aus Messungen (Grenzen siehe TESTKONZEPT). Erfolgsquoten:
/// je 10 Prozentpunkte unter 100 % eine Note schlechter (100 % = 1,0, 90 % = 2,0, ≤ 50 % = 6,0). Zielen: Mittel aus
/// Trefferquote und Anteil sauberer erster Bewegungen (ohne Overshoot, zu kurz, seitlich daneben), dort je 20 Punkte
/// eine Note. Teilaufgaben zählen gleich, damit eine schwache Teilaufgabe sichtbar bleibt.
/// </summary>
public static class TestGrades
{
    public const string Clicks = "clicks";
    public const string Drag = "drag";
    public const string Explorer = "explorer";
    public const string Aim = "aim";

    public static double FromSuccessRate(double rate) => Clamp(1 + ((1 - rate) * 10));

    public static double FromCleanMovementRate(double rate) => Clamp(1 + ((1 - rate) * 5));

    /// <summary>Gesamtnote als Mittel der vorhandenen Testnoten; null ohne Noten.</summary>
    public static double? Overall(IEnumerable<TestGrade?> grades)
    {
        var values = grades.Where(g => g is not null).Select(g => g!.Value).ToArray();
        return values.Length == 0 ? null : Round(values.Average());
    }

    /// <summary>Note eines Tests aus seinen Versuchszeilen; null ohne gewertete Versuche.</summary>
    public static TestGrade? Grade(string testGroup, IReadOnlyList<TrialResultRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var stats = TaskStatistics.Compute(rows).Where(s => s.ValidTrials > 0).ToArray();
        if (stats.Length == 0)
        {
            return null;
        }

        var parts = stats
            .Select(s => Part(TaskKeys.DisplayName(s.Task).Replace("Explorer: ", string.Empty, StringComparison.Ordinal), (double)s.Successes / s.ValidTrials, FromSuccessRate))
            .ToList();

        if (testGroup == Aim)
        {
            parts[0] = parts[0] with { Label = "Trefferquote" };
            var withPath = rows.Where(r => r.IsValid && r.Metrics.ContainsKey(MetricKeys.PrimaryEndAlongPx)).ToArray();
            if (withPath.Length > 0)
            {
                var clean = withPath.Count(r =>
                    r.Metrics.GetValueOrDefault(MetricKeys.Overshoot) == 0
                    && r.Metrics.GetValueOrDefault(MetricKeys.Undershoot) == 0
                    && r.Metrics.GetValueOrDefault(MetricKeys.LateralMiss) == 0);
                parts.Add(Part("Saubere erste Bewegung", (double)clean / withPath.Length, FromCleanMovementRate));
            }
        }

        return new TestGrade(Round(parts.Average(p => p.Grade)), parts);
    }

    private static GradePart Part(string label, double rate, Func<double, double> grade) => new(label, rate, Round(grade(rate)));

    private static double Clamp(double grade) => Math.Clamp(grade, 1, 6);

    private static double Round(double grade) => Math.Round(grade, 1, MidpointRounding.AwayFromZero);
}
