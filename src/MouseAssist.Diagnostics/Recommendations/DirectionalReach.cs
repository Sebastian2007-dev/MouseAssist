using System.Globalization;
using MouseAssist.Core.Assist;
using MouseAssist.Diagnostics.Aiming;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Diagnostics.Statistics;

namespace MouseAssist.Diagnostics.Recommendations;

/// <summary>
/// Reichweite und Richtungsfehler der ersten Bewegung je Richtung (Zielen).
/// Reichweite = (Abstand + Projektion des Bewegungsendes relativ zur Zielmitte) / Abstand; 1 = endet in der Zielmitte.
/// Winkel = Abweichung des Bewegungsendes von der Achse in Grad, positiv = rechts der Bewegungsrichtung.
/// </summary>
public sealed record DirectionReach(AimDirection Direction, int Trials, double MedianReach, double MedianAngleDegrees)
{
    public const int MinTrials = 5;

    /// <summary>Ab dieser relativen Abweichung vom eigenen Mittel aller Richtungen gilt eine Richtung als auffällig.</summary>
    public const double ReachThreshold = 0.12;

    /// <summary>Ab diesem mittleren Winkel gilt eine Richtung als seitlich verzogen.</summary>
    public const double AngleThreshold = 6;

    private static CultureInfo C => CultureInfo.CurrentCulture;

    public static IReadOnlyList<DirectionReach> Compute(IEnumerable<TrialResultRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var usable = rows
            .Where(r => r.Task == TaskKeys.Aim && r.IsValid)
            .Where(r => r.Conditions.ContainsKey("directionDeg") && r.Conditions.GetValueOrDefault("distancePx") > 0)
            .Where(r => r.Metrics.ContainsKey(MetricKeys.PrimaryEndAlongPx) && r.Metrics.ContainsKey(MetricKeys.PrimaryEndLateralPx))
            .ToArray();

        return Enum.GetValues<AimDirection>()
            .Select(d => (Direction: d, Group: usable.Where(r => AimTrialEvaluator.DirectionOf(r.Conditions["directionDeg"]) == d).ToArray()))
            .Where(g => g.Group.Length > 0)
            .Select(g =>
            {
                var reach = g.Group.Select(r => (r.Conditions["distancePx"] + r.Metrics[MetricKeys.PrimaryEndAlongPx]) / r.Conditions["distancePx"]);
                var angle = g.Group.Select(r => Math.Atan2(r.Metrics[MetricKeys.PrimaryEndLateralPx], r.Conditions["distancePx"] + r.Metrics[MetricKeys.PrimaryEndAlongPx]) * 180 / Math.PI);
                return new DirectionReach(g.Direction, g.Group.Length, Distribution.Of(reach)!.Median, Distribution.Of(angle)!.Median);
            })
            .ToArray();
    }

    /// <summary>
    /// Kandidaten für eine richtungsabhängige Empfindlichkeit. Bezugsgröße ist die eigene mittlere Reichweite aller
    /// Richtungen, weil die erste Bewegung üblicherweise etwas zu kurz endet und nachkorrigiert wird; auffällig ist nur
    /// der Unterschied zwischen Richtungen. Windows kennt keine richtungsabhängige Empfindlichkeit – umsetzbar erst mit
    /// dem Hintergrunddienst (Phase 2).
    /// </summary>
    public static IReadOnlyList<string> Candidates(IReadOnlyList<DirectionReach> directions)
    {
        ArgumentNullException.ThrowIfNull(directions);
        var enough = directions.Where(d => d.Trials >= MinTrials).ToArray();
        if (enough.Length < 2)
        {
            return [];
        }

        var overall = Distribution.Of(enough.Select(d => d.MedianReach))!.Median;
        var result = new List<string>();
        foreach (var d in enough)
        {
            var relative = d.MedianReach / overall;
            if (Math.Abs(relative - 1) >= ReachThreshold)
            {
                result.Add(string.Format(
                    C,
                    "{0}: erste Bewegung reicht im Mittel {1:P0} weit (alle Richtungen: {2:P0}) – Empfindlichkeit {3} ×{4:0.00}.",
                    Name(d.Direction),
                    d.MedianReach,
                    overall,
                    Lower(d.Direction),
                    Math.Clamp(1 / relative, 0.7, 1.4)));
            }

            if (Math.Abs(d.MedianAngleDegrees) >= AngleThreshold)
            {
                result.Add(string.Format(
                    C,
                    "{0}: Bewegung zieht im Mittel {1:0}° nach {2} der Bewegungsrichtung – Ausgleich durch leichte Drehung der Bewegung möglich.",
                    Name(d.Direction),
                    Math.Abs(d.MedianAngleDegrees),
                    d.MedianAngleDegrees > 0 ? "rechts" : "links"));
            }
        }

        return result;
    }

    /// <summary>
    /// Drehausgleich (A09): nur wenn mindestens drei Richtungen mit genug Versuchen in dieselbe Richtung ziehen (wie
    /// bei gedrehter Hand/Maus) und der Median ihrer Winkel ≥ <see cref="AngleThreshold"/> ist; sonst 0.
    /// Begrenzt auf ±<see cref="AssistProfile.MaxRotation"/>, auf 0,5° gerundet.
    /// </summary>
    public static double Rotation(IReadOnlyList<DirectionReach> directions)
    {
        ArgumentNullException.ThrowIfNull(directions);
        var angles = directions.Where(d => d.Trials >= MinTrials).Select(d => d.MedianAngleDegrees).ToArray();
        if (angles.Length < 3 || !(angles.All(a => a > 0) || angles.All(a => a < 0)))
        {
            return 0;
        }

        var median = Distribution.Of(angles)!.Median;
        return Math.Abs(median) < AngleThreshold ? 0 : Math.Clamp(Math.Round(median * 2) / 2, -AssistProfile.MaxRotation, AssistProfile.MaxRotation);
    }

    /// <summary>Winkel-Hinweise je Richtung (nur Anzeige, wenn kein gemeinsamer Drehausgleich passt).</summary>
    public static IReadOnlyList<string> AngleNotes(IReadOnlyList<DirectionReach> directions) =>
        Candidates(directions).Where(c => c.Contains("zieht", StringComparison.Ordinal)).ToArray();

    /// <summary>Verstärkung je Richtung nach derselben Regel wie <see cref="Candidates"/>; unauffällige Richtungen 1.</summary>
    public static DirectionalGain Gains(IReadOnlyList<DirectionReach> directions)
    {
        ArgumentNullException.ThrowIfNull(directions);
        var enough = directions.Where(d => d.Trials >= MinTrials).ToArray();
        if (enough.Length < 2)
        {
            return DirectionalGain.Neutral;
        }

        var overall = Distribution.Of(enough.Select(d => d.MedianReach))!.Median;
        double GainOf(AimDirection direction)
        {
            var d = enough.FirstOrDefault(x => x.Direction == direction);
            if (d is null || Math.Abs((d.MedianReach / overall) - 1) < ReachThreshold)
            {
                return 1;
            }

            return Math.Round(Math.Clamp(overall / d.MedianReach, 0.7, 1.4), 2);
        }

        return new DirectionalGain(GainOf(AimDirection.Right), GainOf(AimDirection.Left), GainOf(AimDirection.Up), GainOf(AimDirection.Down));
    }

    private static string Name(AimDirection d) => d switch
    {
        AimDirection.Left => "Nach links",
        AimDirection.Right => "Nach rechts",
        AimDirection.Up => "Nach oben",
        _ => "Nach unten",
    };

    private static string Lower(AimDirection d) => d switch
    {
        AimDirection.Left => "nach links",
        AimDirection.Right => "nach rechts",
        AimDirection.Up => "nach oben",
        _ => "nach unten",
    };
}
