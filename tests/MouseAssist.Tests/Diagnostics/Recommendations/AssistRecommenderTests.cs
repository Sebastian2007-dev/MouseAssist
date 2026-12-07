using MouseAssist.Core.Assist;
using MouseAssist.Diagnostics.Grading;
using MouseAssist.Diagnostics.Recommendations;
using MouseAssist.Diagnostics.Reporting;
using static MouseAssist.Tests.Diagnostics.RowFactory;

namespace MouseAssist.Tests.Diagnostics.Recommendations;

public sealed class AssistRecommenderTests
{
    private static IEnumerable<TrialResultRow> Aims(double degrees, double along, int count = 6, params (string Key, double Value)[] extra) =>
        Enumerable.Range(0, count).Select(_ =>
        {
            var row = Row(TaskKeys.Aim, "Hit", [(MetricKeys.PrimaryEndAlongPx, along), (MetricKeys.PrimaryEndLateralPx, 0), .. extra]);
            return row with { Conditions = new Dictionary<string, double> { ["directionDeg"] = degrees, ["distancePx"] = 300 } };
        });

    [Fact]
    public void Short_reaching_direction_gets_gain_preselected()
    {
        // Wie im Eigentest: nach rechts 79 %, sonst etwa 92 %.
        var rows = Aims(0, -63).Concat(Aims(90, -24)).Concat(Aims(180, -24)).Concat(Aims(270, -24));

        var candidate = Assert.Single(AssistRecommender.Recommend(rows));

        Assert.Equal(AssistCandidateKind.DirectionalGain, candidate.Kind);
        Assert.True(candidate.Preselected);
        Assert.Equal(new DirectionalGain(Right: 1.16), candidate.Contribution.Gain);
        Assert.Equal("nach rechts ×1,16", candidate.ValueText);
        Assert.True(candidate.ApplyTo(AssistProfile.Off with { Enabled = true }).IsActive);
    }

    [Fact]
    public void Lateral_misses_offer_brake_but_not_preselected()
    {
        var rows = Aims(0, -24, 12, (MetricKeys.LateralMiss, 1), (MetricKeys.PeakSpeedPxPerS, 2000)).Concat(Aims(180, -24, 6));

        var brake = Assert.Single(AssistRecommender.Recommend(rows), c => c.Kind == AssistCandidateKind.PrecisionBrake);

        Assert.False(brake.Preselected);
        Assert.Equal(new PrecisionBrake(300, 0.6), brake.Contribution.Brake);
    }

    [Fact]
    public void Too_few_aim_trials_give_nothing() =>
        Assert.Empty(AssistRecommender.Recommend(Aims(0, -100, 4).Concat(Aims(180, -10, 4))));

    [Fact]
    public void Slipping_clicks_get_click_hold_with_drag_as_counter_task()
    {
        var rows = Many(8, TaskKeys.SingleClick, "Success", (MetricKeys.MaxDriftPx, 2), (MetricKeys.MaxHoldMs, 120))
            .Concat(Many(2, TaskKeys.SingleClick, "ReleasedOutsideTarget", (MetricKeys.MaxDriftPx, 6), (MetricKeys.MaxHoldMs, 210)));

        var click = Assert.Single(AssistRecommender.Recommend(rows));

        Assert.Equal(AssistCandidateKind.ClickHold, click.Kind);
        Assert.True(click.Preselected);
        // P95 Drift 6 → 6·1,2 + 1 = 9 (aufgerundet); P95 Haltedauer 210 + 50 → 300 ms.
        Assert.Equal(new ClickHold(9, 300, 0), click.Contribution.Click);
        Assert.Equal([TestGrades.Clicks, TestGrades.Drag], click.RecheckTests);
        Assert.Equal(new ClickHold(9, 300, 0), click.ApplyTo(AssistProfile.Off with { Enabled = true }).Click);
    }

    [Fact]
    public void Too_far_double_clicks_add_release_hold()
    {
        var rows = Many(6, TaskKeys.DoubleClick, "Success", (MetricKeys.MaxDriftPx, 1), (MetricKeys.UpToDownMs, 120), (MetricKeys.SecondClickOffsetPx, 2))
            .Concat(Many(3, TaskKeys.DoubleClick, "TooFarForDoubleClick", (MetricKeys.MaxDriftPx, 1), (MetricKeys.UpToDownMs, 180), (MetricKeys.SecondClickOffsetPx, 8)));

        var click = Assert.Single(AssistRecommender.Recommend(rows));

        Assert.Equal(11, click.Contribution.Click!.Radius); // P95 Versatz 8 · 1,2 → 10 + 1
        Assert.Equal(250, click.Contribution.Click.ReleaseHoldMs);
        Assert.Equal(300, click.Contribution.Click.HoldMs);
    }

    [Fact]
    public void Rare_slips_give_no_click_hold() =>
        Assert.Empty(AssistRecommender.Recommend(Many(19, TaskKeys.SingleClick, "Success").Append(Row(TaskKeys.SingleClick, "DragTriggered"))));

    private static IEnumerable<TrialResultRow> AimsAngled(double degrees, double angle, int count = 6) =>
        Aims(degrees, -24, count).Select(r => r with
        {
            Metrics = new Dictionary<string, double>(r.Metrics) { [MetricKeys.PrimaryEndLateralPx] = 276 * Math.Tan(angle * Math.PI / 180) },
        });

    [Fact]
    public void Same_angle_in_all_directions_gives_rotation()
    {
        var rows = AimsAngled(0, 9).Concat(AimsAngled(90, 7)).Concat(AimsAngled(180, 8)).Concat(AimsAngled(270, 10));

        var rotation = Assert.Single(AssistRecommender.Recommend(rows));

        Assert.Equal(AssistCandidateKind.Rotation, rotation.Kind);
        Assert.Equal(8.5, rotation.Contribution.Rotation);
        Assert.Equal("Bewegung um 8,5° gegen den Uhrzeigersinn drehen", rotation.ValueText);
    }

    [Fact]
    public void Mixed_angles_give_no_rotation() =>
        Assert.DoesNotContain(
            AssistRecommender.Recommend(AimsAngled(0, 9).Concat(AimsAngled(90, -8)).Concat(AimsAngled(180, 8)).Concat(AimsAngled(270, -10))),
            c => c.Kind == AssistCandidateKind.Rotation);
}
