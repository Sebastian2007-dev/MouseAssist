using System.Globalization;
using MouseAssist.App.ClickTasks;
using MouseAssist.App.Drag;
using MouseAssist.App.ExplorerTasks;
using MouseAssist.Core.Input;
using MouseAssist.Diagnostics.Aiming;
using MouseAssist.Diagnostics.Clicks;
using MouseAssist.Diagnostics.Drag;
using MouseAssist.Diagnostics.Explorer;
using MouseAssist.Diagnostics.Grading;
using MouseAssist.Diagnostics.Reporting;

namespace MouseAssist.App.Shell;

/// <summary>Große Kennzahl auf der Ergebnisseite.</summary>
internal sealed record ResultCard(string Value, string Label, string Caption);

/// <summary>Anteil und typische Strecke einer Abweichungsart (Zielen).</summary>
internal sealed record DirectionCell(double Rate, string ValueText, string Caption);

/// <summary>Abweichungen je Bewegungsrichtung (Zielen).</summary>
internal sealed record DirectionBar(string Label, string Arrow, DirectionCell Over, DirectionCell Under, DirectionCell Lateral);

/// <summary>Kurzauswertung eines Tests mit vorläufiger Note (<see cref="TestGrades"/>); keine Diagnose.</summary>
internal sealed record TestResult(
    bool HasData,
    string ShortLine,
    IReadOnlyList<ResultCard> Cards,
    IReadOnlyList<string> Details,
    IReadOnlyList<DirectionBar> Directions,
    TestGrade? Grade = null)
{
    public bool HasDirections => Directions.Count > 0;

    public bool HasGrade => Grade is not null;

    /// <summary>z. B. „2,3“.</summary>
    public string GradeText => Grade is null ? "–" : FormatGrade(Grade.Value);

    public string GradeWord => Grade?.Word ?? string.Empty;

    /// <summary>Teilnoten, z. B. „Doppelklick 95 % → 1,5“.</summary>
    public IReadOnlyList<string> GradeParts => Grade is null
        ? []
        : Grade.Parts.Select(p => string.Format(CultureInfo.CurrentCulture, "{0}: {1:P0} → {2}", p.Label, p.Rate, FormatGrade(p.Grade))).ToArray();

    public static string FormatGrade(double grade) => grade.ToString("0.0", CultureInfo.CurrentCulture);

    public static TestResult Empty { get; } = new(false, "Noch nicht durchgeführt", [], [], []);
}

/// <summary>Baut die Kurzauswertung je Test aus den Versuchszeilen.</summary>
internal static class TestResults
{
    private static CultureInfo C => CultureInfo.CurrentCulture;

    public static TestResult Build(string testKey, SessionReport? session, GestureThresholds thresholds)
    {
        if (session is null || session.Trials.All(t => !t.IsValid))
        {
            return session is null ? TestResult.Empty : new TestResult(false, "Keine gewerteten Versuche", [], ["Es wurden nur Übungsversuche bearbeitet oder alle übersprungen."], []);
        }

        var stats = TaskStatistics.Compute(session.Trials);
        var result = testKey switch
        {
            "clicks" => Clicks(stats, thresholds),
            "drag" => Drag(stats),
            "explorer" => Explorer(stats),
            "aim" => Aim(stats, session.Trials),
            _ => TestResult.Empty,
        };
        return result.HasData ? result with { Grade = TestGrades.Grade(testKey, session.Trials) } : result;
    }

    private static TestResult Clicks(IReadOnlyList<TaskStatistics> stats, GestureThresholds thresholds)
    {
        var cards = stats.Select(s => SuccessCard(s, TaskKeys.DisplayName(s.Task))).ToList();
        var details = new List<string>();
        if (Find(stats, TaskKeys.SingleClick)?.Metrics.GetValueOrDefault(MetricKeys.MaxDriftPx) is { } drift)
        {
            details.Add(string.Format(C, "Bewegung während des Klicks: typisch {0:0.#} px, in 9 von 10 Klicks höchstens {1:0.#} px (Windows erkennt ab {2} px ein Ziehen).", drift.Median, drift.P90, thresholds.DragWidth + 1));
        }

        if (Find(stats, TaskKeys.DoubleClick)?.Metrics.GetValueOrDefault(MetricKeys.DownToDownMs) is { } interval)
        {
            details.Add(string.Format(C, "Doppelklick-Tempo: typisch {0:0} ms zwischen beiden Klicks, langsamste 10 % ab {1:0} ms (Windows-Grenze {2:0} ms).", interval.Median, interval.P90, thresholds.DoubleClickTime.TotalMilliseconds));
        }

        details.AddRange(ErrorLines(stats, o => Enum.TryParse<ClickTrialOutcome>(o, out var v) ? ClickTaskTexts.Outcome(v) : o));
        var total = Overall(stats);
        return new TestResult(true, total, cards, details, []);
    }

    private static TestResult Drag(IReadOnlyList<TaskStatistics> stats)
    {
        var s = stats[0];
        var cards = new List<ResultCard> { SuccessCard(s, "Erfolgreich abgelegt") };
        if (s.Metrics.GetValueOrDefault(MetricKeys.DragStartDelayMs) is { } delay)
        {
            cards.Add(new ResultCard(string.Format(C, "{0:0} ms", delay.Median), "Bis das Ziehen beginnt", "Median"));
        }

        if (s.Metrics.GetValueOrDefault(MetricKeys.DropDeviationPx) is { } deviation)
        {
            cards.Add(new ResultCard(string.Format(C, "{0:0} px", deviation.Median), "Abstand zur Feldmitte", "Median beim Loslassen"));
        }

        var details = ErrorLines(stats, o => Enum.TryParse<DragTrialOutcome>(o, out var v) ? DragTasksViewModel.Outcome(v) : o).ToList();
        return new TestResult(true, Overall(stats), cards, details, []);
    }

    private static TestResult Explorer(IReadOnlyList<TaskStatistics> stats)
    {
        var cards = stats.Select(s => SuccessCard(s, TaskKeys.DisplayName(s.Task).Replace("Explorer: ", string.Empty, StringComparison.Ordinal))).ToList();
        var unintended = stats.Sum(s => s.ErrorCounts.Where(e => e.Key.StartsWith("Unintended", StringComparison.Ordinal)).Sum(e => e.Value));
        var details = new List<string>
        {
            unintended == 0
                ? "Keine ungewollten Aktionen (Öffnen, Umbenennen, Verschieben)."
                : string.Format(C, "{0} ungewollte Aktion(en) – solche Fehler passieren im echten Explorer leicht unbemerkt.", unintended),
        };
        details.AddRange(ErrorLines(stats, o => Enum.TryParse<ExplorerTrialOutcome>(o, out var v) ? ExplorerTasksViewModel.Outcome(v) : o));
        return new TestResult(true, Overall(stats), cards, details, []);
    }

    private static TestResult Aim(IReadOnlyList<TaskStatistics> stats, IReadOnlyList<TrialResultRow> rows)
    {
        var s = stats[0];
        var cards = new List<ResultCard> { SuccessCard(s, "Trefferquote") };
        if (s.Metrics.GetValueOrDefault(MetricKeys.ReactionTimeMs) is { } reaction)
        {
            cards.Add(new ResultCard(string.Format(C, "{0:0} ms", reaction.Median), "Reaktionszeit", "Median bis zur ersten Bewegung"));
        }

        if (s.Metrics.GetValueOrDefault(MetricKeys.AcquisitionMs) is { } toClick)
        {
            cards.Add(new ResultCard(string.Format(C, "{0:0} ms", toClick.Median), "Bis zum Klick", "Median ab Erscheinen"));
        }

        if (s.Metrics.GetValueOrDefault(MetricKeys.ThroughputBitsPerS) is { } throughput)
        {
            cards.Add(new ResultCard(string.Format(C, "{0:0.0} bit/s", throughput.Median), "Durchsatz", "Tempo bei Abstand und Zielgröße (Fitts)"));
        }

        if (s.Metrics.GetValueOrDefault(MetricKeys.Overshoot) is { } overshoot)
        {
            cards.Add(new ResultCard(overshoot.Mean.ToString("P0", C), "Overshoot", "deutlich über das Ziel hinaus"));
        }

        if (s.Metrics.GetValueOrDefault(MetricKeys.Undershoot) is { } undershoot)
        {
            cards.Add(new ResultCard(undershoot.Mean.ToString("P0", C), "Zu kurz", "erste Bewegung endet deutlich vor dem Ziel"));
        }

        if (s.Metrics.GetValueOrDefault(MetricKeys.LateralMiss) is { } lateralMiss)
        {
            cards.Add(new ResultCard(lateralMiss.Mean.ToString("P0", C), "Seitlich daneben", "erste Bewegung endet deutlich neben dem Ziel"));
        }

        var details = new List<string>();
        if (s.Metrics.GetValueOrDefault(MetricKeys.ClickErrorPx) is { } error)
        {
            details.Add(string.Format(C, "Genauigkeit: Klick typisch {0:0.#} px neben der Zielmitte (90 % innerhalb {1:0.#} px).", error.Median, error.P90));
        }

        if (s.Metrics.GetValueOrDefault(MetricKeys.OvershootPx) is { } overshootPx)
        {
            details.Add(string.Format(C, "Wenn übers Ziel hinaus, dann typisch {0:0} px über den Rand.", overshootPx.Median));
        }

        if (s.Metrics.GetValueOrDefault(MetricKeys.UndershootPx) is { } undershootPx)
        {
            details.Add(string.Format(C, "Wenn zu kurz, dann typisch {0:0} px vor dem Rand.", undershootPx.Median));
        }

        var lateralRows = rows.Where(r => r.IsValid && r.Metrics.GetValueOrDefault(MetricKeys.LateralMiss) > 0 && r.Metrics.ContainsKey(MetricKeys.PrimaryEndLateralPx))
            .Select(r => r.Metrics[MetricKeys.PrimaryEndLateralPx]).ToArray();
        if (lateralRows.Length > 0)
        {
            var right = lateralRows.Count(l => l > 0);
            var side = right * 2 > lateralRows.Length ? "meist rechts" : right * 2 < lateralRows.Length ? "meist links" : "gleich oft links und rechts";
            details.Add(string.Format(
                C,
                "Seitlich daneben: {0} der Bewegungsrichtung ({1}× rechts, {2}× links), typisch {3:0} px von der Achse.",
                side,
                right,
                lateralRows.Length - right,
                Diagnostics.Statistics.Distribution.Of(lateralRows.Select(Math.Abs))!.Median));
        }

        if (s.Metrics.GetValueOrDefault(MetricKeys.TargetEntries) is { } entries && entries.Mean > 1.05)
        {
            details.Add(string.Format(C, "Im Schnitt {0:0.0} Anläufe ins Ziel (1 = ohne Korrektur).", entries.Mean));
        }

        if (s.Metrics.GetValueOrDefault(MetricKeys.PeakSpeedPxPerS) is { } speed)
        {
            details.Add(string.Format(C, "Spitzengeschwindigkeit typisch {0:0} px/s.", speed.Median));
        }

        var anticipated = rows.Count(r => r.IsValid && r.Conditions.GetValueOrDefault("anticipated") > 0);
        if (anticipated > 0)
        {
            details.Add(string.Format(C, "{0} Versuch(e) mit Bewegung schon vor dem Erscheinen – ohne Reaktionszeit gewertet.", anticipated));
        }

        var directions = AimDirectionStatistics.FromRows(rows).Select(d => new DirectionBar(
            DirectionName(d.Direction),
            d.Direction switch { AimDirection.Left => "", AimDirection.Right => "", AimDirection.Up => "", _ => "" },
            Cell(d.Overshoots, d.Trials, d.MedianOvershootDistance),
            Cell(d.Undershoots, d.Trials, d.MedianUndershootDistance),
            Cell(d.LateralMisses, d.Trials, d.MedianLateralDistance))).ToArray();

        return new TestResult(true, Overall(stats), cards, details, directions);
    }

    private static DirectionCell Cell(int count, int trials, double? medianDistance) => trials == 0
        ? new DirectionCell(0, "–", "keine Versuche")
        : new DirectionCell(
            (double)count / trials,
            ((double)count / trials).ToString("P0", C),
            string.Format(C, "{0} von {1}{2}", count, trials, medianDistance is { } m ? string.Format(C, " · {0:0} px", m) : string.Empty));

    private static string DirectionName(AimDirection direction) => direction switch
    {
        AimDirection.Left => "Nach links",
        AimDirection.Right => "Nach rechts",
        AimDirection.Up => "Nach oben",
        _ => "Nach unten",
    };

    private static TaskStatistics? Find(IReadOnlyList<TaskStatistics> stats, string task) => stats.FirstOrDefault(s => s.Task == task);

    private static ResultCard SuccessCard(TaskStatistics s, string label) => new(
        s.ValidTrials == 0 ? "–" : ((double)s.Successes / s.ValidTrials).ToString("P0", C),
        label,
        string.Format(C, "{0} von {1} gelungen", s.Successes, s.ValidTrials));

    private static string Overall(IReadOnlyList<TaskStatistics> stats)
    {
        var valid = stats.Sum(s => s.ValidTrials);
        var ok = stats.Sum(s => s.Successes);
        return valid == 0 ? "Keine gewerteten Versuche" : string.Format(C, "{0} von {1} gelungen ({2:P0})", ok, valid, (double)ok / valid);
    }

    private static IEnumerable<string> ErrorLines(IReadOnlyList<TaskStatistics> stats, Func<string, string> outcomeText)
    {
        var errors = stats.SelectMany(s => s.ErrorCounts)
            .GroupBy(e => e.Key)
            .Select(g => (Text: outcomeText(g.Key), Count: g.Sum(e => e.Value)))
            .OrderByDescending(e => e.Count)
            .Take(3)
            .ToArray();
        if (errors.Length > 0)
        {
            yield return "Häufigste Abweichungen: " + string.Join(", ", errors.Select(e => string.Format(C, "{0} ({1}×)", e.Text, e.Count)));
        }
    }
}
