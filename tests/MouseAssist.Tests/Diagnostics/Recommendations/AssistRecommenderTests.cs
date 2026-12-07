using MouseAssist.Core.Assist;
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
}
