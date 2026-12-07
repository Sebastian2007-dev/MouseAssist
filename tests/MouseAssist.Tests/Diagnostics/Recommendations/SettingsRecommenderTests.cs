using MouseAssist.Core.Settings;
using MouseAssist.Diagnostics.Recommendations;
using MouseAssist.Diagnostics.Reporting;
using static MouseAssist.Tests.Diagnostics.RowFactory;

namespace MouseAssist.Tests.Diagnostics.Recommendations;

public sealed class SettingsRecommenderTests
{
    private static readonly MouseSettings Defaults = new(500, 4, 4, 4, 4, 10, EnhancePointerPrecision: true);

    private static IEnumerable<TrialResultRow> Doubles(int count, double intervalMs, string outcome = "Success") =>
        Many(count, TaskKeys.DoubleClick, outcome, (MetricKeys.DownToDownMs, intervalMs), (MetricKeys.SecondClickOffsetPx, 1));

    private static IEnumerable<TrialResultRow> Separates(int count, double intervalMs, string outcome) =>
        Many(count, TaskKeys.SeparateClicks, outcome, (MetricKeys.DownToDownMs, intervalMs));

    [Fact]
    public void Merged_separate_clicks_with_fast_doubles_lower_double_click_time()
    {
        var rows = Doubles(20, 200).Concat(Separates(10, 380, "MergedIntoDoubleClick"));

        var result = SettingsRecommender.Recommend(rows, Defaults, 1);

        var r = Assert.Single(result.Recommendations);
        Assert.Equal(MouseSettingKind.DoubleClickTime, r.Kind);
        Assert.Equal(250, r.Proposed.DoubleClickTimeMs);
        Assert.Contains("keines", r.Reason, StringComparison.Ordinal);
        Assert.Equal(["clicks", "explorer"], r.RecheckTests);
    }

    [Fact]
    public void Merged_separate_clicks_without_room_give_note_instead_of_change()
    {
        var rows = Doubles(20, 480).Concat(Separates(10, 400, "MergedIntoDoubleClick"));

        var result = SettingsRecommender.Recommend(rows, Defaults, 1);

        Assert.Empty(result.Recommendations);
        Assert.Contains(result.Notes, n => n.Contains("längere Pause", StringComparison.Ordinal));
    }

    [Fact]
    public void Too_slow_doubles_raise_time_unless_separate_clicks_would_merge()
    {
        var slow = Doubles(15, 450).Concat(Doubles(5, 600, "TooSlowForDoubleClick")).ToArray();

        var raised = SettingsRecommender.Recommend(slow.Concat(Separates(10, 1200, "Success")), Defaults, 1);
        Assert.Equal(650, Assert.Single(raised.Recommendations).Proposed.DoubleClickTimeMs);

        var blocked = SettingsRecommender.Recommend(slow.Concat(Separates(10, 620, "Success")), Defaults, 1);
        Assert.Empty(blocked.Recommendations);
        Assert.Single(blocked.Notes);
    }

    [Fact]
    public void Too_few_trials_or_rare_errors_change_nothing()
    {
        Assert.Empty(SettingsRecommender.Recommend(Doubles(4, 600, "TooSlowForDoubleClick"), Defaults, 1).Recommendations);
        Assert.Empty(SettingsRecommender.Recommend(Doubles(19, 300).Concat(Doubles(1, 600, "TooSlowForDoubleClick")), Defaults, 1).Recommendations);
    }

    [Fact]
    public void Click_drift_raises_drag_threshold_in_windows_units()
    {
        var rows = Many(18, TaskKeys.SingleClick, "Success", (MetricKeys.MaxDriftPx, 3))
            .Concat(Many(2, TaskKeys.SingleClick, "DragTriggered", (MetricKeys.MaxDriftPx, 9)));

        var r = Assert.Single(SettingsRecommender.Recommend(rows, Defaults, 1.5).Recommendations);

        Assert.Equal(MouseSettingKind.DragThreshold, r.Kind);
        Assert.Equal(9, r.Proposed.DragWidth); // ceil(9 · 1,2 / 1,5) + 1
        Assert.Contains("drag", r.RecheckTests);
    }

    [Fact]
    public void Overshoot_with_acceleration_suggests_turning_it_off_and_lateral_gives_note()
    {
        var rows = Many(4, TaskKeys.Aim, "Hit", (MetricKeys.PrimaryEndAlongPx, 0), (MetricKeys.Overshoot, 1))
            .Concat(Many(6, TaskKeys.Aim, "Hit", (MetricKeys.PrimaryEndAlongPx, 0), (MetricKeys.LateralMiss, 1)));

        var result = SettingsRecommender.Recommend(rows, Defaults, 1);

        Assert.Equal(MouseSettingKind.EnhancePointerPrecision, Assert.Single(result.Recommendations).Kind);
        Assert.Single(result.Notes);

        var withoutAcceleration = SettingsRecommender.Recommend(rows, Defaults with { EnhancePointerPrecision = false }, 1);
        Assert.Equal(8, Assert.Single(withoutAcceleration.Recommendations).Proposed.PointerSpeed);
    }

    [Fact]
    public void Dominant_undershoot_suggests_faster_pointer_even_with_some_overshoot()
    {
        // Ähnlich dem Pilot: 85 % zu kurz, 20 % über das Ziel (unter der Grenze für die Beschleunigung).
        var rows = Many(17, TaskKeys.Aim, "Hit", (MetricKeys.PrimaryEndAlongPx, -40), (MetricKeys.Undershoot, 1))
            .Concat(Many(3, TaskKeys.Aim, "Hit", (MetricKeys.PrimaryEndAlongPx, 0)))
            .Select((r, i) => i % 5 == 0 ? r with { Metrics = new Dictionary<string, double>(r.Metrics) { [MetricKeys.Overshoot] = 1 } } : r);

        var r = Assert.Single(SettingsRecommender.Recommend(rows, Defaults, 1).Recommendations);

        Assert.Equal(MouseSettingKind.PointerSpeed, r.Kind);
        Assert.Equal(12, r.Proposed.PointerSpeed);
    }

    [Fact]
    public void Apply_to_changes_only_the_recommended_values()
    {
        var rows = Doubles(20, 200).Concat(Separates(10, 380, "MergedIntoDoubleClick"));
        var r = SettingsRecommender.Recommend(rows, Defaults, 1).Recommendations[0];
        var other = Defaults with { PointerSpeed = 14 };

        Assert.Equal(other with { DoubleClickTimeMs = 250 }, r.ApplyTo(other));
    }
}
