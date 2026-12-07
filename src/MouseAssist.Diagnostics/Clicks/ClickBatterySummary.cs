namespace MouseAssist.Diagnostics.Clicks;

/// <summary>Kurzübersicht je Aufgabe; Übungsversuche ausgeschlossen, Abbrüche separat (TESTKONZEPT.md, Abschnitt 3).</summary>
/// <param name="ValidTrials">Ausgewertete, nicht übersprungene Versuche.</param>
public sealed record ClickTaskSummary(
    ClickTaskKind Kind,
    int ValidTrials,
    int SkippedTrials,
    int Successes,
    IReadOnlyDictionary<ClickTrialOutcome, int> ErrorCounts)
{
    /// <summary>Fehlerquote = fehlerhafte / gültige Versuche; null ohne gültige Versuche.</summary>
    public double? ErrorRate => ValidTrials == 0 ? null : (double)(ValidTrials - Successes) / ValidTrials;
}

public static class ClickBatterySummary
{
    public static IReadOnlyList<ClickTaskSummary> Create(IEnumerable<ClickTrialRecord> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        return results
            .Where(r => !r.Spec.IsPractice)
            .GroupBy(r => r.Spec.Kind)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var evaluated = g.Where(r => !r.Skipped && r.Evaluation is not null).Select(r => r.Evaluation!).ToArray();
                return new ClickTaskSummary(
                    g.Key,
                    evaluated.Length,
                    g.Count(r => r.Skipped),
                    evaluated.Count(e => e.Outcome == ClickTrialOutcome.Success),
                    evaluated
                        .Where(e => e.Outcome != ClickTrialOutcome.Success)
                        .GroupBy(e => e.Outcome)
                        .ToDictionary(e => e.Key, e => e.Count()));
            })
            .ToArray();
    }
}
