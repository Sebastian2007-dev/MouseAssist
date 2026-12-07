using System.Globalization;
using MouseAssist.Core.Assist;
using MouseAssist.Diagnostics.Grading;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Diagnostics.Statistics;

namespace MouseAssist.Diagnostics.Recommendations;

public enum AssistCandidateKind
{
    DirectionalGain,
    PrecisionBrake,
    ClickHold,
    Rotation,
}

/// <summary>Ein Baustein des individuellen Profils für den Hintergrunddienst.</summary>
/// <param name="Preselected">Aus den Daten abgeleitet und vorausgewählt; experimentelle Bausteine nicht.</param>
/// <param name="RecheckTests">Tests (<see cref="TestGrades"/>-Gruppen), die danach wiederholt werden, inkl. Gegenaufgabe.</param>
public sealed record AssistCandidate(
    AssistCandidateKind Kind,
    string Title,
    string ValueText,
    string Reason,
    bool Preselected,
    AssistProfile Contribution,
    IReadOnlyList<string> RecheckTests)
{
    public AssistProfile ApplyTo(AssistProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return Kind switch
        {
            AssistCandidateKind.DirectionalGain => profile with { Gain = Contribution.Gain },
            AssistCandidateKind.ClickHold => profile with { Click = Contribution.Click },
            AssistCandidateKind.Rotation => profile with { Rotation = Contribution.Rotation },
            _ => profile with { Brake = Contribution.Brake },
        };
    }
}

/// <summary>
/// Leitet Bausteine des individuellen Profils aus den Zielen- und Klickversuchen ab (A03, A09, A10). Vorläufige Regeln, Prüfung per
/// Nachtest; siehe TESTKONZEPT §3a.
/// </summary>
public static class AssistRecommender
{
    public const int MinAimTrials = 10;

    public const int MinClickTrials = 5;

    private static CultureInfo C => CultureInfo.CurrentCulture;

    public static IReadOnlyList<AssistCandidate> Recommend(IEnumerable<TrialResultRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var all = rows.ToArray();
        var result = new List<AssistCandidate>();
        if (ClickHold(all) is { } click)
        {
            result.Add(click);
        }

        var aims = all.Where(r => r.IsValid && r.Task == TaskKeys.Aim && r.Metrics.ContainsKey(MetricKeys.PrimaryEndAlongPx)).ToArray();
        if (aims.Length < MinAimTrials)
        {
            return result;
        }

        var directions = DirectionReach.Compute(aims);
        var rotation = DirectionReach.Rotation(directions);
        if (rotation != 0)
        {
            result.Add(new AssistCandidate(
                AssistCandidateKind.Rotation,
                "Drehausgleich",
                string.Format(C, "Bewegung um {0:0.#}° {1} drehen", Math.Abs(rotation), rotation > 0 ? "gegen den Uhrzeigersinn" : "im Uhrzeigersinn"),
                string.Format(C, "In fast allen Richtungen zieht Ihre Bewegung um etwa {0:0.#}° nach {1} – als wäre die Maus leicht gedreht. Der Dienst dreht jede Bewegung um diesen Winkel zurück.", Math.Abs(rotation), rotation > 0 ? "rechts" : "links"),
                Preselected: true,
                AssistProfile.Off with { Rotation = rotation },
                [TestGrades.Aim]));
        }

        var gains = DirectionReach.Gains(directions);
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
                AssistProfile.Off with { Gain = gains },
                [TestGrades.Aim]));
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
                AssistProfile.Off with { Brake = new PrecisionBrake(slow, 0.6) },
                [TestGrades.Aim]));
        }

        return result;
    }

    /// <summary>
    /// Klickstabilisierung (A03): Klicks rutschen ab (Up außerhalb) oder lösen Ziehen aus, bzw. der zweite Klick eines
    /// Doppelklicks landet zu weit weg. Radius aus der Klickdrift, Haltezeit aus der Haltedauer; Gegenaufgabe Ziehen.
    /// </summary>
    private static AssistCandidate? ClickHold(TrialResultRow[] rows)
    {
        var clicks = rows.Where(r => r.IsValid && r.Task is TaskKeys.SingleClick or TaskKeys.DoubleClick or TaskKeys.SeparateClicks).ToArray();
        if (clicks.Length < MinClickTrials)
        {
            return null;
        }

        var slipped = clicks.Count(r => r.Outcome is "ReleasedOutsideTarget" or "DragTriggered");
        var doubles = clicks.Where(r => r.Task == TaskKeys.DoubleClick).ToArray();
        var tooFar = doubles.Count(r => r.Outcome == "TooFarForDoubleClick");
        var slips = IsFrequent(slipped, clicks.Length);
        var release = doubles.Length >= MinClickTrials && IsFrequent(tooFar, doubles.Length);
        if (!slips && !release)
        {
            return null;
        }

        var drift = Distribution.Of(Values(clicks, MetricKeys.MaxDriftPx))?.P95 ?? 4;
        var offset = release ? Distribution.Of(Values(doubles, MetricKeys.SecondClickOffsetPx))?.P95 ?? 0 : 0;
        var radius = Math.Clamp((int)Math.Ceiling(Math.Max(drift, offset) * 1.2) + 1, 3, 20);
        var hold = Distribution.Of(Values(clicks, MetricKeys.MaxHoldMs))?.P95 is { } h ? Math.Clamp(RoundUp(h + 50, 50), 150, 500) : 300;
        var releaseMs = !release ? 0
            : Distribution.Of(Values(doubles, MetricKeys.UpToDownMs))?.P95 is { } gap ? Math.Clamp(RoundUp(gap + 50, 50), 100, 500) : 250;

        var value = string.Format(C, "Zeiger bleibt bis {0} px Wackeln stehen, {1} ms nach dem Drücken", radius, hold)
            + (releaseMs > 0 ? string.Format(C, " und {0} ms nach dem Loslassen", releaseMs) : string.Empty);
        var reasons = new List<string>();
        if (slips)
        {
            reasons.Add(string.Format(C, "Bei {0} von {1} Klicks ist die Maus beim Drücken verrutscht (abgerutscht oder als Ziehen erkannt).", slipped, clicks.Length));
        }

        if (release)
        {
            reasons.Add(string.Format(C, "Bei {0} von {1} Doppelklicks landete der zweite Klick zu weit weg.", tooFar, doubles.Length));
        }

        reasons.Add("Kleine Bewegungen kurz nach dem Drücken werden ignoriert; wer weiter zieht, zieht normal. Der Ziehen-Test wird zur Kontrolle mit wiederholt.");
        return new AssistCandidate(
            AssistCandidateKind.ClickHold,
            "Klicks ruhig halten",
            value,
            string.Join(" ", reasons),
            Preselected: true,
            AssistProfile.Off with { Click = new ClickHold(radius, hold, releaseMs) },
            [TestGrades.Clicks, TestGrades.Drag]);
    }

    private static double[] Values(IEnumerable<TrialResultRow> rows, string metric) =>
        rows.Where(r => r.Metrics.ContainsKey(metric)).Select(r => r.Metrics[metric]).ToArray();

    private static bool IsFrequent(int errors, int trials) => errors >= 2 && (double)errors / trials >= 0.1;

    private static int RoundUp(double value, int step) => (int)Math.Ceiling(value / step) * step;

    private static double Rate(TrialResultRow[] rows, string metric) => rows.Count(r => r.Metrics.GetValueOrDefault(metric) > 0) / (double)rows.Length;
}
