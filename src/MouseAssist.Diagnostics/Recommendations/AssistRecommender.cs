using System.Globalization;
using MouseAssist.Core.Assist;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Diagnostics.Statistics;

namespace MouseAssist.Diagnostics.Recommendations;

public enum AssistCandidateKind
{
    DirectionalGain,
    PrecisionBrake,
}

/// <summary>Ein Baustein des individuellen Profils für den Hintergrunddienst.</summary>
/// <param name="Preselected">Aus den Daten abgeleitet und vorausgewählt; experimentelle Bausteine nicht.</param>
public sealed record AssistCandidate(AssistCandidateKind Kind, string Title, string ValueText, string Reason, bool Preselected, AssistProfile Contribution)
{
    public AssistProfile ApplyTo(AssistProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return Kind switch
        {
            AssistCandidateKind.DirectionalGain => profile with { Gain = Contribution.Gain },
            _ => profile with { Brake = Contribution.Brake },
        };
    }
}

/// <summary>
/// Leitet Bausteine des individuellen Profils aus den Zielen-Versuchen ab (A09, A10). Vorläufige Regeln, Prüfung per
/// Nachtest; siehe TESTKONZEPT §3a.
/// </summary>
public static class AssistRecommender
{
    public const int MinAimTrials = 10;

    private static CultureInfo C => CultureInfo.CurrentCulture;

    public static IReadOnlyList<AssistCandidate> Recommend(IEnumerable<TrialResultRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var aims = rows.Where(r => r.IsValid && r.Task == TaskKeys.Aim && r.Metrics.ContainsKey(MetricKeys.PrimaryEndAlongPx)).ToArray();
        if (aims.Length < MinAimTrials)
        {
            return [];
        }

        var result = new List<AssistCandidate>();
        var gains = DirectionReach.Gains(DirectionReach.Compute(aims));
        if (!gains.IsNeutral)
        {
            var parts = new[] { ("rechts", gains.Right), ("links", gains.Left), ("oben", gains.Up), ("unten", gains.Down) }
                .Where(p => p.Item2 != 1)
                .Select(p => string.Format(C, "nach {0} ×{1:0.00}", p.Item1, p.Item2));
            result.Add(new AssistCandidate(
                AssistCandidateKind.DirectionalGain,
                "Empfindlichkeit je Richtung",
                string.Join(", ", parts),
                "Ihre erste Zielbewegung reicht in diesen Richtungen deutlich anders weit als in den übrigen. Der Zeiger wird dort entsprechend stärker oder schwächer bewegt; andere Richtungen bleiben gleich.",
                Preselected: true,
                AssistProfile.Off with { Gain = gains }));
        }

        var lateral = Rate(aims, MetricKeys.LateralMiss);
        var over = Rate(aims, MetricKeys.Overshoot);
        if (lateral >= 0.3 || over >= 0.25)
        {
            var peak = Distribution.Of(aims.Where(r => r.Metrics.ContainsKey(MetricKeys.PeakSpeedPxPerS)).Select(r => r.Metrics[MetricKeys.PeakSpeedPxPerS]));
            var slow = Math.Round(Math.Clamp((peak?.Median ?? 1500) * 0.15, 100, 600) / 10) * 10;
            result.Add(new AssistCandidate(
                AssistCandidateKind.PrecisionBrake,
                "Präzisionsbremse (experimentell)",
                string.Format(C, "unter {0:0} px/s nur 60 % der Bewegung", slow),
                string.Format(C, "In {0:P0} der Zielversuche endete die erste Bewegung neben dem Ziel, in {1:P0} ging sie darüber hinaus. Beim langsamen Nachkorrigieren bewegt sich der Zeiger feiner; schnelle Bewegungen bleiben gleich. Noch nicht belegt – der Nachtest zeigt, ob es hilft.", lateral, over),
                Preselected: false,
                AssistProfile.Off with { Brake = new PrecisionBrake(slow, 0.6) }));
        }

        return result;
    }

    private static double Rate(TrialResultRow[] rows, string metric) => rows.Count(r => r.Metrics.GetValueOrDefault(metric) > 0) / (double)rows.Length;
}
