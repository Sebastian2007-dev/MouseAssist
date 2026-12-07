using System.Globalization;
using MouseAssist.Core.Settings;
using MouseAssist.Diagnostics.Grading;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Diagnostics.Statistics;

namespace MouseAssist.Diagnostics.Recommendations;

public enum MouseSettingKind
{
    DoubleClickTime,
    DoubleClickArea,
    DragThreshold,
    PointerSpeed,
    EnhancePointerPrecision,
}

/// <summary>Ein Änderungsvorschlag mit Begründung und den Tests, mit denen er nachgeprüft wird.</summary>
public sealed record SettingRecommendation(
    MouseSettingKind Kind,
    string Title,
    string CurrentText,
    string ProposedText,
    string Reason,
    MouseSettings Proposed,
    IReadOnlyList<string> RecheckTests)
{
    /// <summary>Überträgt nur die Werte dieses Vorschlags auf <paramref name="settings"/>.</summary>
    public MouseSettings ApplyTo(MouseSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Kind switch
        {
            MouseSettingKind.DoubleClickTime => settings with { DoubleClickTimeMs = Proposed.DoubleClickTimeMs },
            MouseSettingKind.DoubleClickArea => settings with { DoubleClickWidth = Proposed.DoubleClickWidth, DoubleClickHeight = Proposed.DoubleClickHeight },
            MouseSettingKind.DragThreshold => settings with { DragWidth = Proposed.DragWidth, DragHeight = Proposed.DragHeight },
            MouseSettingKind.PointerSpeed => settings with { PointerSpeed = Proposed.PointerSpeed },
            MouseSettingKind.EnhancePointerPrecision => settings with { EnhancePointerPrecision = Proposed.EnhancePointerPrecision },
            _ => settings,
        };
    }
}

/// <summary>Vorschläge, Hinweise ohne Einstellungsänderung und Richtungshinweise (Drehausgleich, noch nicht umsetzbar).</summary>
public sealed record RecommendationResult(
    IReadOnlyList<SettingRecommendation> Recommendations,
    IReadOnlyList<string> Notes,
    IReadOnlyList<string> DirectionalCandidates);

/// <summary>
/// Leitet Kandidaten für native Windows-Einstellungen aus gewerteten Versuchen ab (SOFTWAREPLAN „Adaptive Empfehlungen“).
/// Regeln und Grenzen sind vorläufig und werden per Nachtest geprüft; Gegenaufgaben (z. B. getrennte Klicks gegen
/// längere Doppelklickzeit) begrenzen jeden Vorschlag. Bei zu wenigen Versuchen kein Vorschlag.
/// </summary>
public static class SettingsRecommender
{
    /// <summary>Mindestzahl gewerteter Versuche je Teilaufgabe.</summary>
    public const int MinTrials = 5;

    /// <summary>Ab so vielen Fehlern einer Art (und mindestens <see cref="MinErrorRate"/>) wird reagiert.</summary>
    public const int MinErrors = 2;

    public const double MinErrorRate = 0.1;

    private const int MaxAreaUnits = 16;
    private const int MaxDragUnits = 16;

    private static CultureInfo C => CultureInfo.CurrentCulture;

    /// <param name="rows">Versuchszeilen aller Tests (Übung und Übersprungenes werden ignoriert).</param>
    /// <param name="current">Aktuelle Einstellungen.</param>
    /// <param name="pixelsPerUnit">Gemessene Pixel je Windows-Einheit (Skalierung, z. B. 1,5 bei 150 %).</param>
    public static RecommendationResult Recommend(IEnumerable<TrialResultRow> rows, MouseSettings current, double pixelsPerUnit)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(pixelsPerUnit, 0);

        var valid = rows.Where(r => r.IsValid).ToArray();
        var recommendations = new List<SettingRecommendation>();
        var notes = new List<string>();

        DoubleClickTime(valid, current, recommendations, notes);
        DoubleClickArea(valid, current, pixelsPerUnit, recommendations);
        DragThreshold(valid, current, pixelsPerUnit, recommendations);
        Pointer(valid, current, recommendations, notes);

        var directions = DirectionReach.Compute(valid);
        // Ziehen alle Richtungen gleich, übernimmt der Drehausgleich (AssistRecommender); sonst nur Hinweise.
        return new RecommendationResult(recommendations, notes, DirectionReach.Rotation(directions) != 0 ? [] : DirectionReach.AngleNotes(directions));
    }

    private static void DoubleClickTime(TrialResultRow[] rows, MouseSettings current, List<SettingRecommendation> output, List<string> notes)
    {
        var doubles = Of(rows, TaskKeys.DoubleClick);
        var separates = Of(rows, TaskKeys.SeparateClicks);
        var doubleIntervals = Values(doubles, MetricKeys.DownToDownMs);
        var separateIntervals = Values(separates, MetricKeys.DownToDownMs);
        if (doubles.Length < MinTrials || doubleIntervals.Length < MinTrials)
        {
            return;
        }

        var t = current.DoubleClickTimeMs;
        var needed = Distribution.Of(doubleIntervals)!.P95;
        var candidate = Math.Clamp(RoundUp(needed + 50, 50), MouseSettings.MinDoubleClickTimeMs, MouseSettings.MaxDoubleClickTimeMs);
        var tooSlow = Count(doubles, "TooSlowForDoubleClick");
        var merged = Count(separates, "MergedIntoDoubleClick");
        var mergedRelevant = separates.Length >= MinTrials && IsFrequent(merged, separates.Length);

        if (IsFrequent(tooSlow, doubles.Length) && candidate > t)
        {
            var wouldMerge = separateIntervals.Count(i => i < candidate);
            if (separateIntervals.Length > 0 && (double)wouldMerge / separateIntervals.Length > 0.2)
            {
                notes.Add(string.Format(C, "Doppelklicks waren {0}× zu langsam, aber eine längere Doppelklickzeit würde {1} von {2} getrennten Klickpaaren zu Doppelklicks machen – daher kein Vorschlag.", tooSlow, wouldMerge, separateIntervals.Length));
                return;
            }

            output.Add(Recommendation(
                MouseSettingKind.DoubleClickTime,
                current with { DoubleClickTimeMs = candidate },
                t,
                candidate,
                string.Format(C, "{0} von {1} Doppelklicks waren für Windows zu langsam. 95 % Ihrer Doppelklicks liegen unter {2:0} ms; {3} ms lassen etwas Reserve.", tooSlow, doubles.Length, needed, candidate)));
            return;
        }

        if (mergedRelevant)
        {
            if (candidate < t)
            {
                var stillMerged = separateIntervals.Count(i => i < candidate);
                output.Add(Recommendation(
                    MouseSettingKind.DoubleClickTime,
                    current with { DoubleClickTimeMs = candidate },
                    t,
                    candidate,
                    string.Format(
                        C,
                        "{0} von {1} getrennten Klickpaaren hat Windows als Doppelklick gewertet. Ihre Doppelklicks sind schnell (95 % unter {2:0} ms), daher reicht eine kürzere Doppelklickzeit; {3}",
                        merged,
                        separates.Length,
                        needed,
                        stillMerged == 0
                            ? "dann hätte keines Ihrer getrennten Klickpaare als Doppelklick gegolten."
                            : string.Format(C, "{0} getrennte Paare wären trotzdem noch zu schnell.", stillMerged))));
            }
            else
            {
                notes.Add(string.Format(C, "{0} von {1} getrennten Klickpaaren galten als Doppelklick. Eine kürzere Doppelklickzeit würde Ihre eigenen Doppelklicks stören – bei getrennten Klicks hilft eine längere Pause (über {2} ms).", merged, separates.Length, t));
            }
        }
    }

    private static void DoubleClickArea(TrialResultRow[] rows, MouseSettings current, double scale, List<SettingRecommendation> output)
    {
        var doubles = Of(rows, TaskKeys.DoubleClick);
        var offsets = Values(doubles, MetricKeys.SecondClickOffsetPx);
        var tooFar = Count(doubles, "TooFarForDoubleClick");
        if (doubles.Length < MinTrials || offsets.Length < MinTrials || !IsFrequent(tooFar, doubles.Length))
        {
            return;
        }

        // Bereich ist um den ersten Klick zentriert: doppelte Abweichung plus Reserve.
        var needed = Distribution.Of(offsets)!.P95;
        var units = Math.Min(MaxAreaUnits, (int)Math.Ceiling(((2 * needed) + 2) / scale));
        var currentUnits = Math.Max(current.DoubleClickWidth, current.DoubleClickHeight);
        if (units <= currentUnits)
        {
            return;
        }

        output.Add(new SettingRecommendation(
            MouseSettingKind.DoubleClickArea,
            "Doppelklick-Bereich",
            string.Format(C, "{0} × {1} px", current.DoubleClickWidth, current.DoubleClickHeight),
            string.Format(C, "{0} × {0} px", units),
            string.Format(C, "{0} von {1} Doppelklicks scheiterten, weil der zweite Klick zu weit vom ersten entfernt war (95 % innerhalb {2:0.#} px).", tooFar, doubles.Length, needed),
            current with { DoubleClickWidth = units, DoubleClickHeight = units },
            [TestGrades.Clicks, TestGrades.Explorer]));
    }

    private static void DragThreshold(TrialResultRow[] rows, MouseSettings current, double scale, List<SettingRecommendation> output)
    {
        var clicks = rows.Where(r => r.Task is TaskKeys.SingleClick or TaskKeys.DoubleClick or TaskKeys.SeparateClicks).ToArray();
        var drifts = Values(clicks, MetricKeys.MaxDriftPx);
        var triggered = Count(clicks, "DragTriggered");
        if (clicks.Length < MinTrials || drifts.Length < MinTrials || triggered < MinErrors || (double)triggered / clicks.Length < 0.05)
        {
            return;
        }

        var needed = Distribution.Of(drifts)!.P95;
        var units = Math.Min(MaxDragUnits, (int)Math.Ceiling(needed * 1.2 / scale) + 1);
        var currentUnits = Math.Max(current.DragWidth, current.DragHeight);
        if (units <= currentUnits)
        {
            return;
        }

        output.Add(new SettingRecommendation(
            MouseSettingKind.DragThreshold,
            "Ziehen beginnt ab",
            string.Format(C, "{0} px", currentUnits),
            string.Format(C, "{0} px", units),
            string.Format(C, "Bei {0} von {1} Klicks hat sich die Maus während des Drückens so weit bewegt, dass Windows Ziehen erkannt hätte (95 % der Klicks bewegen sich höchstens {2:0.#} px). Absichtliches Ziehen wird im Nachtest geprüft.", triggered, clicks.Length, needed),
            current with { DragWidth = units, DragHeight = units },
            [TestGrades.Clicks, TestGrades.Drag, TestGrades.Explorer]));
    }

    private static void Pointer(TrialResultRow[] rows, MouseSettings current, List<SettingRecommendation> output, List<string> notes)
    {
        var aims = Of(rows, TaskKeys.Aim).Where(r => r.Metrics.ContainsKey(MetricKeys.PrimaryEndAlongPx)).ToArray();
        if (aims.Length < 10)
        {
            return;
        }

        var over = Rate(aims, MetricKeys.Overshoot);
        var under = Rate(aims, MetricKeys.Undershoot);
        var lateral = Rate(aims, MetricKeys.LateralMiss);

        if (current.EnhancePointerPrecision && over >= 0.25)
        {
            output.Add(new SettingRecommendation(
                MouseSettingKind.EnhancePointerPrecision,
                "Zeigerbeschleunigung verbessern",
                "an",
                "aus",
                string.Format(C, "In {0:P0} der Zielversuche ging der Zeiger über das Ziel hinaus. Die Beschleunigung verstärkt schnelle Bewegungen zusätzlich; ohne sie ist die Strecke gleichmäßiger.", over),
                current with { EnhancePointerPrecision = false },
                [TestGrades.Aim]));
        }
        else if (over >= 0.3 && over > under && current.PointerSpeed > MouseSettings.MinPointerSpeed)
        {
            var speed = Math.Max(MouseSettings.MinPointerSpeed, current.PointerSpeed - 2);
            output.Add(Speed(current, speed, string.Format(C, "In {0:P0} der Zielversuche ging der Zeiger über das Ziel hinaus, nur in {1:P0} blieb er zu kurz. Etwas langsamer kann das Überschießen verringern.", over, under)));
        }
        else if (under >= 0.4 && under >= 2 * over && current.PointerSpeed < MouseSettings.MaxPointerSpeed)
        {
            // Zu kurz überwiegt deutlich; Overshoot zählt jeden Moment vor dem Klick, auch Korrekturen, daher Verhältnis statt fester Grenze.
            var speed = Math.Min(MouseSettings.MaxPointerSpeed, current.PointerSpeed + 2);
            output.Add(Speed(current, speed, string.Format(C, "In {0:P0} der Zielversuche endete die erste Bewegung vor dem Ziel, über das Ziel hinaus nur in {1:P0}. Etwas schneller kann Nachkorrekturen sparen; der Nachtest zeigt, ob dann das Überschießen zunimmt.", under, over)));
        }

        if (lateral >= 0.3)
        {
            notes.Add(string.Format(C, "In {0:P0} der Zielversuche endete die erste Bewegung seitlich neben dem Ziel. Dafür gibt es keine passende Windows-Einstellung; Haltung von Hand und Maus kann eine Rolle spielen.", lateral));
        }
    }

    private static SettingRecommendation Speed(MouseSettings current, int speed, string reason) => new(
        MouseSettingKind.PointerSpeed,
        "Zeigergeschwindigkeit",
        string.Format(C, "{0} von 20", current.PointerSpeed),
        string.Format(C, "{0} von 20", speed),
        reason,
        current with { PointerSpeed = speed },
        [TestGrades.Aim]);

    private static SettingRecommendation Recommendation(MouseSettingKind kind, MouseSettings proposed, int from, int to, string reason) => new(
        kind,
        "Doppelklickzeit",
        string.Format(C, "{0} ms", from),
        string.Format(C, "{0} ms", to),
        reason,
        proposed,
        [TestGrades.Clicks, TestGrades.Explorer]);

    private static TrialResultRow[] Of(TrialResultRow[] rows, string task) => rows.Where(r => r.Task == task).ToArray();

    private static double[] Values(IEnumerable<TrialResultRow> rows, string metric) =>
        rows.Where(r => r.Metrics.ContainsKey(metric)).Select(r => r.Metrics[metric]).ToArray();

    private static int Count(IEnumerable<TrialResultRow> rows, string outcome) => rows.Count(r => r.Outcome == outcome);

    private static double Rate(TrialResultRow[] rows, string metric) => rows.Count(r => r.Metrics.GetValueOrDefault(metric) > 0) / (double)rows.Length;

    private static bool IsFrequent(int errors, int trials) => errors >= MinErrors && (double)errors / trials >= MinErrorRate;

    private static int RoundUp(double value, int step) => (int)Math.Ceiling(value / step) * step;
}
