using MouseAssist.Diagnostics.Clicks;

namespace MouseAssist.Tests.Diagnostics.Clicks;

public class ClickBatteryPlannerTests
{
    private static readonly ClickBatteryOptions Options = new();

    [Fact]
    public void Default_plan_matches_test_concept_counts_plus_practice()
    {
        var plan = ClickBatteryPlanner.Create(Options, seed: 1);

        Assert.Equal(30, plan.Count(s => s.Kind == ClickTaskKind.SingleClick && !s.IsPractice));
        Assert.Equal(20, plan.Count(s => s.Kind == ClickTaskKind.DoubleClick && !s.IsPractice));
        Assert.Equal(15, plan.Count(s => s.Kind == ClickTaskKind.SeparateClicks && !s.IsPractice));
        Assert.Equal(9, plan.Count(s => s.IsPractice));
    }

    [Fact]
    public void Blocks_are_in_order_with_practice_first()
    {
        var plan = ClickBatteryPlanner.Create(Options, seed: 1);

        Assert.Equal(Enumerable.Range(0, plan.Count), plan.Select(s => s.Index));
        foreach (var block in plan.GroupBy(s => s.Kind))
        {
            Assert.All(block.Take(3), s => Assert.True(s.IsPractice));
            Assert.All(block.Skip(3), s => Assert.False(s.IsPractice));
        }

        Assert.Equal(
            [ClickTaskKind.SingleClick, ClickTaskKind.DoubleClick, ClickTaskKind.SeparateClicks],
            plan.Select(s => s.Kind).Distinct());
    }

    [Fact]
    public void Single_click_size_and_distance_combinations_are_balanced()
    {
        var real = ClickBatteryPlanner.Create(Options, seed: 7).Where(s => s.Kind == ClickTaskKind.SingleClick && !s.IsPractice);

        var counts = real.GroupBy(s => (s.TargetSize, s.Distance)).Select(g => g.Count()).ToArray();

        Assert.Equal(6, counts.Length);
        Assert.All(counts, c => Assert.Equal(5, c));
    }

    [Fact]
    public void Same_seed_gives_same_plan_and_different_seed_differs()
    {
        Assert.Equal(ClickBatteryPlanner.Create(Options, 42), ClickBatteryPlanner.Create(Options, 42));
        Assert.NotEqual(
            ClickBatteryPlanner.Create(Options, 42).Select(s => s.AngleDegrees),
            ClickBatteryPlanner.Create(Options, 43).Select(s => s.AngleDegrees));
    }

    [Fact]
    public void Layout_values_are_within_bounds()
    {
        var plan = ClickBatteryPlanner.Create(Options, 3);

        Assert.All(plan, s =>
        {
            Assert.InRange(s.AngleDegrees, 0, 360);
            Assert.True(s.TargetSize > 0);
            Assert.InRange(s.Distance, 0, 300);
        });
    }

    [Fact]
    public void Invalid_options_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => ClickBatteryPlanner.Create(Options with { SingleClickTargetSizes = [] }, 1));
        Assert.Throws<ArgumentException>(() => ClickBatteryPlanner.Create(Options with { DoubleClickTrials = -1 }, 1));
    }
}
