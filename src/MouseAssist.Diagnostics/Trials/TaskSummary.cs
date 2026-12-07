namespace MouseAssist.Diagnostics.Trials;

/// <summary>Kurzübersicht je Aufgabe; Übungsversuche ausgeschlossen, Abbrüche separat (TESTKONZEPT.md, Abschnitt 3).</summary>
/// <param name="ValidTrials">Bewertete, nicht übersprungene Versuche.</param>
public sealed record TaskSummary<TKey, TOutcome>(
    TKey Key,
    int ValidTrials,
    int SkippedTrials,
    int Successes,
    IReadOnlyDictionary<TOutcome, int> ErrorCounts)
    where TOutcome : notnull
{
    /// <summary>Fehlerquote = fehlerhafte / gültige Versuche; null ohne gültige Versuche.</summary>
    public double? ErrorRate => ValidTrials == 0 ? null : (double)(ValidTrials - Successes) / ValidTrials;
}

public static class TaskSummary
{
    public static IReadOnlyList<TaskSummary<TKey, TOutcome>> Create<TSpec, TLayout, TEvaluation, TKey, TOutcome>(
        IEnumerable<TrialRecord<TSpec, TLayout, TEvaluation>> results,
        Func<TSpec, TKey> key,
        Func<TEvaluation, TOutcome> outcome,
        TOutcome success)
        where TSpec : ITrialSpec
        where TEvaluation : class
        where TOutcome : notnull
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(outcome);

        var comparer = EqualityComparer<TOutcome>.Default;
        return results
            .Where(r => !r.Spec.IsPractice)
            .GroupBy(r => key(r.Spec))
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var outcomes = g.Where(r => !r.Skipped && r.Evaluation is not null).Select(r => outcome(r.Evaluation!)).ToArray();
                return new TaskSummary<TKey, TOutcome>(
                    g.Key,
                    outcomes.Length,
                    g.Count(r => r.Skipped),
                    outcomes.Count(o => comparer.Equals(o, success)),
                    outcomes.Where(o => !comparer.Equals(o, success)).GroupBy(o => o).ToDictionary(o => o.Key, o => o.Count()));
            })
            .ToArray();
    }
}
