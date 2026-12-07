using MouseAssist.Core.Input;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Aiming;
using MouseAssist.Diagnostics.Clicks;
using MouseAssist.Diagnostics.Drag;
using MouseAssist.Diagnostics.Explorer;
using MouseAssist.Diagnostics.Trials;

namespace MouseAssist.Diagnostics.Reporting;

/// <summary>Überführt die Ergebnisse der Aufgabenbatterien in <see cref="TrialResultRow"/>.</summary>
public static class TrialRows
{
    public static IReadOnlyList<TrialResultRow> FromClicks(IEnumerable<TrialRecord<ClickTrialSpec, ScreenRect, ClickTrialEvaluation>> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        return results.Select(r =>
        {
            var task = r.Spec.Kind switch
            {
                ClickTaskKind.SingleClick => TaskKeys.SingleClick,
                ClickTaskKind.DoubleClick => TaskKeys.DoubleClick,
                ClickTaskKind.SeparateClicks => TaskKeys.SeparateClicks,
                _ => r.Spec.Kind.ToString(),
            };
            var conditions = new Dictionary<string, double>
            {
                ["targetSizeDip"] = r.Spec.TargetSize,
                ["distanceDip"] = r.Spec.Distance,
                ["targetWidthPx"] = r.Layout.Width,
                ["targetHeightPx"] = r.Layout.Height,
            };
            var metrics = new Dictionary<string, double>();
            AddAcquisition(metrics, r.StartTime, r.Events);
            if (r.Evaluation is { } e)
            {
                Add(metrics, MetricKeys.MaxDriftPx, e.MaxDrift);
                Add(metrics, MetricKeys.MaxHoldMs, e.Presses.Where(p => p.Button == MouseButton.Left).Take(r.Spec.Kind.ExpectedPressCount())
                    .Select(p => p.HoldDuration?.TotalMilliseconds).Max());
                Add(metrics, MetricKeys.DownToDownMs, e.DownToDownInterval?.TotalMilliseconds);
                Add(metrics, MetricKeys.UpToDownMs, e.UpToDownGap?.TotalMilliseconds);
                Add(metrics, MetricKeys.SecondClickOffsetPx, e.SecondClickOffset);
            }

            return Row(task, r, r.Evaluation?.Outcome, ClickTrialOutcome.Success, conditions, metrics);
        }).ToArray();
    }

    public static IReadOnlyList<TrialResultRow> FromDrag(IEnumerable<TrialRecord<DragTrialSpec, DragTrialLayout, DragTrialEvaluation>> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        return results.Select(r =>
        {
            var conditions = new Dictionary<string, double>
            {
                ["objectSizeDip"] = r.Spec.ObjectSize,
                ["zoneSizeDip"] = r.Spec.ZoneSize,
                ["distanceDip"] = r.Spec.Distance,
            };
            var metrics = new Dictionary<string, double>();
            AddAcquisition(metrics, r.StartTime, r.Events);
            if (r.Evaluation is { } e)
            {
                Add(metrics, MetricKeys.DragStartDelayMs, e.StartDelay?.TotalMilliseconds);
                Add(metrics, MetricKeys.DragDurationMs, e.DragDuration?.TotalMilliseconds);
                Add(metrics, MetricKeys.DropDeviationPx, e.DropDeviation);
                Add(metrics, MetricKeys.DropOutsideZonePx, e.DropDistanceOutsideZone);
            }

            return Row(TaskKeys.Drag, r, r.Evaluation?.Outcome, DragTrialOutcome.Success, conditions, metrics);
        }).ToArray();
    }

    public static IReadOnlyList<TrialResultRow> FromExplorer(IEnumerable<TrialRecord<ExplorerTrialSpec, ExplorerLayout, ExplorerTrialEvaluation>> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        return results.Select(r =>
        {
            var task = r.Spec.Kind switch
            {
                ExplorerTaskKind.Open => TaskKeys.ExplorerOpen,
                ExplorerTaskKind.Move => TaskKeys.ExplorerMove,
                ExplorerTaskKind.Rename => TaskKeys.ExplorerRename,
                _ => r.Spec.Kind.ToString(),
            };

            // Eintragsnamen sind Dummy-Daten und werden trotzdem nicht exportiert; nur ob vorausgewählt.
            var conditions = new Dictionary<string, double>
            {
                ["targetPreselected"] = r.Spec.InitiallySelectedId == r.Spec.TargetId ? 1 : 0,
            };
            var metrics = new Dictionary<string, double>();
            AddAcquisition(metrics, r.StartTime, r.Events);
            if (r.Evaluation is { } e)
            {
                metrics[MetricKeys.UnintendedActions] = e.UnintendedActionCount;
            }

            return Row(task, r, r.Evaluation?.Outcome, ExplorerTrialOutcome.Success, conditions, metrics);
        }).ToArray();
    }

    public static IReadOnlyList<TrialResultRow> FromAiming(IEnumerable<TrialRecord<AimTrialSpec, AimTrialLayout, AimTrialEvaluation>> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        return results.Select(r =>
        {
            var conditions = new Dictionary<string, double>
            {
                ["targetSizeDip"] = r.Spec.TargetSize,
                ["targetDiameterPx"] = r.Layout.TargetRadius * 2,
                ["foreperiodMs"] = r.Spec.Foreperiod.TotalMilliseconds,
            };
            var metrics = new Dictionary<string, double>();
            AddAcquisition(metrics, r.StartTime, r.Events);
            if (r.Evaluation is { } e)
            {
                conditions["distancePx"] = e.TargetDistance;
                conditions["directionDeg"] = e.DirectionDegrees;
                conditions["anticipated"] = e.Anticipated ? 1 : 0;
                if (!e.Anticipated)
                {
                    Add(metrics, MetricKeys.ReactionTimeMs, e.ReactionTime?.TotalMilliseconds);
                }

                Add(metrics, MetricKeys.MovementTimeMs, e.MovementTime?.TotalMilliseconds);
                Add(metrics, MetricKeys.ClickErrorPx, e.ClickError);
                Add(metrics, MetricKeys.PeakSpeedPxPerS, e.PeakSpeed);
                if (e.IndexOfDifficulty > 0)
                {
                    conditions[MetricKeys.IndexOfDifficultyBits] = e.IndexOfDifficulty;
                }

                Add(metrics, MetricKeys.ThroughputBitsPerS, e.Throughput);
                metrics[MetricKeys.Overshoot] = e.Overshoot ? 1 : 0;
                if (e.Overshoot)
                {
                    metrics[MetricKeys.OvershootPx] = e.OvershootDistance;
                }

                metrics[MetricKeys.TargetEntries] = e.TargetEntries;
                if (e.PrimaryEndAlong is { } along && e.PrimaryEndLateral is { } lateral)
                {
                    metrics[MetricKeys.PrimaryEndAlongPx] = along;
                    metrics[MetricKeys.PrimaryEndLateralPx] = lateral;
                    metrics[MetricKeys.Undershoot] = e.Undershoot ? 1 : 0;
                    metrics[MetricKeys.LateralMiss] = e.LateralMiss ? 1 : 0;
                    if (e.Undershoot)
                    {
                        metrics[MetricKeys.UndershootPx] = e.UndershootDistance;
                    }
                }
            }

            return Row(TaskKeys.Aim, r, r.Evaluation?.Outcome, AimTrialOutcome.Hit, conditions, metrics);
        }).ToArray();
    }

    private static TrialResultRow Row<TSpec, TLayout, TEvaluation, TOutcome>(
        string task,
        TrialRecord<TSpec, TLayout, TEvaluation> record,
        TOutcome? outcome,
        TOutcome success,
        Dictionary<string, double> conditions,
        Dictionary<string, double> metrics)
        where TSpec : ITrialSpec
        where TEvaluation : class
        where TOutcome : struct, Enum =>
        new(
            task,
            record.Spec.Index,
            record.Spec.IsPractice,
            record.Skipped,
            outcome?.ToString(),
            outcome is { } o ? EqualityComparer<TOutcome>.Default.Equals(o, success) : null,
            record.StartTime,
            record.EndTime,
            conditions,
            metrics,
            record.Events);

    private static void AddAcquisition(Dictionary<string, double> metrics, MonotonicTimestamp start, IReadOnlyList<InputEvent> events)
    {
        foreach (var e in events)
        {
            if (e.Kind == InputEventKind.ButtonDown)
            {
                metrics[MetricKeys.AcquisitionMs] = (e.Timestamp - start).TotalMilliseconds;
                return;
            }
        }
    }

    private static void Add(Dictionary<string, double> metrics, string key, double? value)
    {
        if (value is { } v && double.IsFinite(v))
        {
            metrics[key] = v;
        }
    }
}
