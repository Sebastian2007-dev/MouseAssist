using MouseAssist.Core.Input;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Trials;

namespace MouseAssist.Diagnostics.Clicks;

/// <summary>Klickaufgaben: Layout ist das Zielrechteck in Bildschirmpixeln.</summary>
public sealed class ClickTrialProtocol : ITrialProtocol<ClickTrialSpec, ScreenRect, ClickTrialEvaluation>
{
    /// <param name="settleTime">Wartezeit nach dem letzten Klick; mindestens die Doppelklickzeit.</param>
    public ClickTrialProtocol(GestureThresholds thresholds, TimeSpan settleTime)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        Thresholds = thresholds;
        SettleTime = settleTime > thresholds.DoubleClickTime ? settleTime : thresholds.DoubleClickTime;
    }

    public GestureThresholds Thresholds { get; }

    public TimeSpan SettleTime { get; }

    public bool IsComplete(ClickTrialSpec spec, ScreenRect layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now)
    {
        ArgumentNullException.ThrowIfNull(spec);
        return ClickTrialCompletion.IsComplete(spec.Kind, events, now, Thresholds, SettleTime);
    }

    public ClickTrialEvaluation Evaluate(ClickTrialSpec spec, ScreenRect layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now)
    {
        ArgumentNullException.ThrowIfNull(spec);
        return ClickTrialEvaluator.Evaluate(spec.Kind, layout, events, Thresholds);
    }
}

public static class ClickBatterySummary
{
    public static IReadOnlyList<TaskSummary<ClickTaskKind, ClickTrialOutcome>> Create(
        IEnumerable<TrialRecord<ClickTrialSpec, ScreenRect, ClickTrialEvaluation>> results) =>
        TaskSummary.Create(results, s => s.Kind, e => e.Outcome, ClickTrialOutcome.Success);
}
