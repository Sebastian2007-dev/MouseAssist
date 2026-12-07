using MouseAssist.Diagnostics.Aiming;
using MouseAssist.Diagnostics.Recommendations;
using MouseAssist.Diagnostics.Reporting;
using static MouseAssist.Tests.Diagnostics.RowFactory;

namespace MouseAssist.Tests.Diagnostics.Recommendations;

public sealed class DirectionalReachTests
{
    private static IEnumerable<TrialResultRow> Aims(double degrees, double along, double lateral, int count = 6) =>
        Enumerable.Range(0, count).Select(_ =>
        {
            var row = Row(TaskKeys.Aim, "Hit", (MetricKeys.PrimaryEndAlongPx, along), (MetricKeys.PrimaryEndLateralPx, lateral));
            return row with { Conditions = new Dictionary<string, double> { ["directionDeg"] = degrees, ["distancePx"] = 300 } };
        });

    [Fact]
    public void Direction_reaching_less_than_the_others_gets_higher_sensitivity()
    {
        var rows = Aims(0, -30, 0).Concat(Aims(90, -30, 0)).Concat(Aims(180, -120, 0)).Concat(Aims(270, -30, 0)).ToArray();

        var reach = DirectionReach.Compute(rows);
        var candidates = DirectionReach.Candidates(reach);

        Assert.Equal(0.6, reach.Single(d => d.Direction == AimDirection.Left).MedianReach, 6);
        var line = Assert.Single(candidates);
        Assert.StartsWith("Nach links", line, StringComparison.Ordinal);
        Assert.Contains("1,40", line, StringComparison.Ordinal); // 0,9 / 0,6 = 1,5, begrenzt auf 1,4
    }

    [Fact]
    public void Common_undershoot_in_all_directions_is_no_directional_candidate_but_angle_is()
    {
        var rows = Aims(0, -60, 60).Concat(Aims(90, -60, 0)).Concat(Aims(180, -60, 0)).Concat(Aims(270, -60, 0)).ToArray();

        var line = Assert.Single(DirectionReach.Candidates(DirectionReach.Compute(rows)));

        Assert.StartsWith("Nach rechts: Bewegung zieht im Mittel 14° nach rechts", line, StringComparison.Ordinal);
    }

    [Fact]
    public void Too_few_trials_give_no_candidates() =>
        Assert.Empty(DirectionReach.Candidates(DirectionReach.Compute(Aims(0, -30, 0, 4).Concat(Aims(180, -150, 0, 4)))));
}
