using MouseAssist.Core.Input;

namespace MouseAssist.Diagnostics.Clicks;

/// <summary>Messwerte und Ergebnis eines Klickversuchs.</summary>
/// <param name="MaxDrift">Größte Klickdrift der ausgewerteten (ersten erwarteten) linken Drücke in Pixeln.</param>
/// <param name="DownToDownInterval">Doppelklickintervall Down2 − Down1.</param>
/// <param name="UpToDownGap">Pause Up1 → Down2.</param>
/// <param name="SecondClickOffset">Distanz Down1 → Down2 in Pixeln.</param>
/// <param name="FormsSystemDoubleClick">Ob Windows die ersten beiden linken Klicks mit den verwendeten Schwellen als Doppelklick werten würde.</param>
public sealed record ClickTrialEvaluation(
    ClickTrialOutcome Outcome,
    int LeftPressCount,
    int OtherButtonPressCount,
    double? MaxDrift,
    TimeSpan? DownToDownInterval,
    TimeSpan? UpToDownGap,
    double? SecondClickOffset,
    bool? FormsSystemDoubleClick,
    IReadOnlyList<ButtonPress> Presses);

/// <summary>
/// Legt fest, was je Aufgabe als erwartete Aktion gilt, und klassifiziert Abweichungen.
/// Prüfreihenfolge: kein Klick → falsche Taste → Ziel verfehlt → nicht losgelassen → Drag →
/// aufgabenspezifische Prüfungen → zusätzliche Klicks.
/// </summary>
public static class ClickTrialEvaluator
{
    public static ClickTrialEvaluation Evaluate(
        ClickTaskKind kind,
        ScreenRect target,
        IReadOnlyList<InputEvent> events,
        GestureThresholds thresholds)
    {
        var presses = ButtonPressExtractor.Extract(events, thresholds);
        var left = presses.Where(p => p.Button == MouseButton.Left).ToArray();
        var otherCount = presses.Count - left.Length;
        var considered = left.Take(kind.ExpectedPressCount()).ToArray();

        TimeSpan? downToDown = null;
        TimeSpan? upToDown = null;
        double? offset = null;
        bool? formsDoubleClick = null;
        if (left.Length >= 2)
        {
            var (first, second) = (left[0], left[1]);
            downToDown = second.DownTime - first.DownTime;
            upToDown = first.UpTime is { } up1 ? second.DownTime - up1 : null;
            offset = first.DownPosition.DistanceTo(second.DownPosition);
            formsDoubleClick = thresholds.FormsDoubleClick(first.DownTime, first.DownPosition, second.DownTime, second.DownPosition);
        }

        var outcome = Classify(kind, target, presses, left, considered, thresholds);

        return new ClickTrialEvaluation(
            outcome,
            left.Length,
            otherCount,
            considered.Length == 0 ? null : considered.Max(p => p.MaxDrift),
            downToDown,
            upToDown,
            offset,
            formsDoubleClick,
            presses);
    }

    private static ClickTrialOutcome Classify(
        ClickTaskKind kind,
        ScreenRect target,
        IReadOnlyList<ButtonPress> presses,
        ButtonPress[] left,
        ButtonPress[] considered,
        GestureThresholds thresholds)
    {
        if (presses.Count == 0)
        {
            return ClickTrialOutcome.NoClick;
        }

        if (presses.Count != left.Length)
        {
            return ClickTrialOutcome.WrongButton;
        }

        // Für den Doppelklick zählt nur Down1 im Ziel; Windows prüft für Down2 den Doppelklick-Bereich.
        var mustHitTarget = kind == ClickTaskKind.DoubleClick ? considered.Take(1) : considered;
        if (mustHitTarget.Any(p => !target.Contains(p.DownPosition)))
        {
            return ClickTrialOutcome.MissedTarget;
        }

        if (considered.Any(p => !p.IsReleased))
        {
            return ClickTrialOutcome.PressNotReleased;
        }

        if (considered.Any(p => p.ExceededDragArea))
        {
            return ClickTrialOutcome.DragTriggered;
        }

        switch (kind)
        {
            case ClickTaskKind.SingleClick:
                if (!target.Contains(considered[0].UpPosition!.Value))
                {
                    return ClickTrialOutcome.ReleasedOutsideTarget;
                }

                break;

            case ClickTaskKind.DoubleClick:
                if (considered.Length < 2)
                {
                    return ClickTrialOutcome.MissingSecondClick;
                }

                if (!thresholds.IsWithinDoubleClickTime(considered[0].DownTime, considered[1].DownTime))
                {
                    return ClickTrialOutcome.TooSlowForDoubleClick;
                }

                if (!thresholds.IsWithinDoubleClickArea(considered[0].DownPosition, considered[1].DownPosition))
                {
                    return ClickTrialOutcome.TooFarForDoubleClick;
                }

                break;

            case ClickTaskKind.SeparateClicks:
                if (considered.Length < 2)
                {
                    return ClickTrialOutcome.MissingSecondClick;
                }

                if (thresholds.FormsDoubleClick(considered[0].DownTime, considered[0].DownPosition, considered[1].DownTime, considered[1].DownPosition))
                {
                    return ClickTrialOutcome.MergedIntoDoubleClick;
                }

                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }

        return left.Length > kind.ExpectedPressCount() ? ClickTrialOutcome.ExtraClicks : ClickTrialOutcome.Success;
    }
}
