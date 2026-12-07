using MouseAssist.Core.Input;

namespace MouseAssist.Diagnostics.Trials;

/// <summary>
/// Bewertet abgeschlossene Versuche mit veränderten Ereignissen neu (A11), z. B. so, wie der Hintergrunddienst sie
/// verändert hätte. Übersprungene oder unbewertete Versuche bleiben unverändert.
/// </summary>
public static class TrialReplay
{
    public static IReadOnlyList<TrialRecord<TSpec, TLayout, TEvaluation>> Reevaluate<TSpec, TLayout, TEvaluation>(
        IEnumerable<TrialRecord<TSpec, TLayout, TEvaluation>> results,
        ITrialProtocol<TSpec, TLayout, TEvaluation> protocol,
        Func<IReadOnlyList<InputEvent>, IReadOnlyList<InputEvent>> transform)
        where TEvaluation : class
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(protocol);
        ArgumentNullException.ThrowIfNull(transform);
        return results.Select(r =>
        {
            if (r.Skipped || r.Evaluation is null)
            {
                return r;
            }

            var events = transform(r.Events);
            return r with { Events = events, Evaluation = protocol.Evaluate(r.Spec, r.Layout, events, r.EndTime) };
        }).ToArray();
    }
}
