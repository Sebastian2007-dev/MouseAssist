using MouseAssist.Core.Input;
using MouseAssist.Core.Input.Synthetic;
using MouseAssist.Diagnostics.Aiming;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Diagnostics.Trials;
using static MouseAssist.Tests.Diagnostics.Clicks.ClickTestData;

namespace MouseAssist.Tests.Diagnostics.Aiming;

public class AimTrialEvaluatorTests
{
    /// <summary>Start (100, 300), Ziel rechts bei (400, 300) mit Radius 20: Abstand 300, hinterer Rand bei 320.</summary>
    private static readonly AimTrialLayout Right = new(new ScreenPoint(400, 300), 20, new ScreenPoint(100, 300), Ms(0));

    private static InputSequenceBuilder FromStart(AimTrialLayout layout) => new(layout.Start, layout.Onset);

    [Fact]
    public void Direct_hit_measures_reaction_movement_and_error()
    {
        var events = FromStart(Right).Wait(250).MoveTo(new ScreenPoint(395, 302), TimeSpan.FromMilliseconds(300), 10).Wait(50).Click().Build();

        var e = AimTrialEvaluator.Evaluate(Right, events);

        Assert.Equal(AimTrialOutcome.Hit, e.Outcome);
        Assert.Equal(AimDirection.Right, e.Direction);
        Assert.Equal(TimeSpan.FromMilliseconds(280), e.ReactionTime); // erster Schritt nach 250 + 30 ms
        Assert.False(e.Anticipated);
        Assert.Equal(TimeSpan.FromMilliseconds(320), e.MovementTime);
        Assert.Equal(TimeSpan.FromMilliseconds(600), e.TimeToClick);
        Assert.Equal(Math.Sqrt(29), e.ClickError!.Value, 6);
        Assert.False(e.Overshoot);
        Assert.Equal(1, e.TargetEntries);
        Assert.True(e.PeakSpeed > 900); // 29,5 px je 30 ms ≈ 983 px/s
        Assert.False(e.Undershoot);
        Assert.False(e.LateralMiss);
    }

    [Fact]
    public void First_movement_stopping_short_is_undershoot()
    {
        var events = FromStart(Right).Wait(200)
            .MoveTo(new ScreenPoint(330, 300), TimeSpan.FromMilliseconds(100), 10) // schnell bis 70 px vor die Mitte
            .Wait(200)
            .MoveTo(new ScreenPoint(400, 300), TimeSpan.FromMilliseconds(300), 10) // langsame Korrektur
            .Click().Build();

        var e = AimTrialEvaluator.Evaluate(Right, events);

        Assert.Equal(AimTrialOutcome.Hit, e.Outcome);
        Assert.True(e.Undershoot);
        Assert.Equal(-70, e.PrimaryEndAlong!.Value, 6);
        Assert.Equal(50, e.UndershootDistance, 6); // vorderer Rand bei −20, Strecke ab dem Rand
        Assert.False(e.LateralMiss);
        Assert.False(e.Overshoot);
    }

    [Fact]
    public void Slightly_short_first_movement_on_long_distance_is_normal()
    {
        // 300 px Abstand: Toleranz 10 % = 30 px vor dem vorderen Rand (−20) → erst unter −50 zu kurz.
        var events = FromStart(Right).Wait(200)
            .MoveTo(new ScreenPoint(352, 300), TimeSpan.FromMilliseconds(100), 10)
            .Wait(200)
            .MoveTo(new ScreenPoint(400, 300), TimeSpan.FromMilliseconds(300), 10)
            .Click().Build();

        var e = AimTrialEvaluator.Evaluate(Right, events);

        Assert.False(e.Undershoot);
        Assert.Equal(Math.Log2((300.0 / 40) + 1), e.IndexOfDifficulty, 6);
        Assert.Equal(e.IndexOfDifficulty / e.MovementTime!.Value.TotalSeconds, e.Throughput!.Value, 6);
    }

    [Fact]
    public void First_movement_ending_beside_target_is_lateral_miss_with_side()
    {
        var events = FromStart(Right).Wait(200)
            .MoveTo(new ScreenPoint(400, 340), TimeSpan.FromMilliseconds(100), 10) // 40 px unterhalb = rechts der Bewegung nach rechts
            .Wait(200)
            .MoveTo(new ScreenPoint(400, 300), TimeSpan.FromMilliseconds(300), 10)
            .Click().Build();

        var e = AimTrialEvaluator.Evaluate(Right, events);

        Assert.True(e.LateralMiss);
        Assert.Equal(40, e.PrimaryEndLateral!.Value, 6);
        Assert.False(e.Undershoot);
    }

    [Fact]
    public void Lateral_sign_follows_movement_direction()
    {
        // Bewegung nach oben; Ende 40 px links auf dem Bildschirm = links der Bewegungsrichtung.
        var up = new AimTrialLayout(new ScreenPoint(300, 100), 20, new ScreenPoint(300, 400), Ms(0));
        var events = FromStart(up).Wait(200)
            .MoveTo(new ScreenPoint(260, 100), TimeSpan.FromMilliseconds(100), 10)
            .Wait(200)
            .MoveTo(new ScreenPoint(300, 100), TimeSpan.FromMilliseconds(300), 10)
            .Click().Build();

        var e = AimTrialEvaluator.Evaluate(up, events);

        Assert.Equal(AimDirection.Up, e.Direction);
        Assert.True(e.LateralMiss);
        Assert.Equal(-40, e.PrimaryEndLateral!.Value, 6);
    }

    [Fact]
    public void Passing_beyond_far_edge_is_overshoot_with_distance()
    {
        var events = FromStart(Right).Wait(200)
            .MoveTo(new ScreenPoint(350, 300), TimeSpan.FromMilliseconds(150), 5)
            .MoveTo(new ScreenPoint(450, 300), TimeSpan.FromMilliseconds(50), 2) // über 420 hinaus
            .MoveTo(new ScreenPoint(405, 300), TimeSpan.FromMilliseconds(100), 3)
            .Click().Build();

        var e = AimTrialEvaluator.Evaluate(Right, events);

        Assert.Equal(AimTrialOutcome.Hit, e.Outcome);
        Assert.True(e.Overshoot);
        Assert.Equal(30, e.OvershootDistance, 6);
        Assert.Equal(2, e.TargetEntries);
    }

    [Fact]
    public void Reaching_far_edge_exactly_is_not_overshoot()
    {
        var events = FromStart(Right).Wait(200).MoveTo(new ScreenPoint(420, 300), TimeSpan.FromMilliseconds(200), 5).Click().Build();

        var e = AimTrialEvaluator.Evaluate(Right, events);

        Assert.False(e.Overshoot);
        Assert.Equal(AimTrialOutcome.Hit, e.Outcome); // Rand gehört zum Ziel
    }

    [Fact]
    public void Overshoot_is_measured_along_movement_axis_for_left_direction()
    {
        var left = new AimTrialLayout(new ScreenPoint(100, 300), 20, new ScreenPoint(400, 300), Ms(0));
        var events = FromStart(left).Wait(200)
            .MoveTo(new ScreenPoint(60, 300), TimeSpan.FromMilliseconds(200), 5)
            .MoveTo(new ScreenPoint(100, 300), TimeSpan.FromMilliseconds(100), 2)
            .Click().Build();

        var e = AimTrialEvaluator.Evaluate(left, events);

        Assert.Equal(AimDirection.Left, e.Direction);
        Assert.True(e.Overshoot);
        Assert.Equal(20, e.OvershootDistance, 6);
    }

    [Fact]
    public void Movement_right_after_onset_is_anticipated()
    {
        var events = FromStart(Right).Wait(30).MoveTo(new ScreenPoint(400, 300)).Wait(300).Click().Build();

        var e = AimTrialEvaluator.Evaluate(Right, events);

        Assert.True(e.Anticipated);
        var row = TrialRows.FromAiming([Record(e, events)]).Single();
        Assert.False(row.Metrics.ContainsKey(MetricKeys.ReactionTimeMs));
        Assert.Equal(1, row.Conditions["anticipated"]);
    }

    [Fact]
    public void Click_outside_is_miss_and_right_button_is_wrong_button()
    {
        var miss = FromStart(Right).Wait(200).MoveTo(new ScreenPoint(370, 300)).Click().Build();
        var wrong = FromStart(Right).Wait(200).MoveTo(new ScreenPoint(400, 300)).Click(MouseButton.Right).Build();

        Assert.Equal(AimTrialOutcome.Miss, AimTrialEvaluator.Evaluate(Right, miss).Outcome);
        Assert.Equal(30, AimTrialEvaluator.Evaluate(Right, miss).ClickError);
        Assert.Equal(AimTrialOutcome.WrongButton, AimTrialEvaluator.Evaluate(Right, wrong).Outcome);
    }

    [Fact]
    public void Movement_after_down_is_ignored_for_overshoot()
    {
        var events = FromStart(Right).Wait(200).MoveTo(new ScreenPoint(400, 300)).Down().MoveTo(new ScreenPoint(500, 300)).Up().Build();

        Assert.False(AimTrialEvaluator.Evaluate(Right, events).Overshoot);
    }

    [Theory]
    [InlineData(0, AimDirection.Right)]
    [InlineData(44.9, AimDirection.Right)]
    [InlineData(45, AimDirection.Down)]
    [InlineData(180, AimDirection.Left)]
    [InlineData(270, AimDirection.Up)]
    [InlineData(-30, AimDirection.Right)]
    [InlineData(315, AimDirection.Right)]
    public void Direction_sectors(double degrees, AimDirection expected) => Assert.Equal(expected, AimTrialEvaluator.DirectionOf(degrees));

    [Fact]
    public void Protocol_completes_only_after_press_and_release_inside_trial()
    {
        var protocol = new AimTrialProtocol();
        var spec = new AimTrialSpec(0, false, 40, 300, 0, TimeSpan.Zero);
        var upOnly = InputEvent.ButtonUp(Ms(10), new ScreenPoint(1, 1), MouseButton.Left, PressedButtons.None, InputOrigin.Synthetic);

        Assert.False(protocol.IsComplete(spec, Right, [upOnly], Ms(20)));
        Assert.False(protocol.IsComplete(spec, Right, FromStart(Right).Down().Build(), Ms(20)));
        Assert.True(protocol.IsComplete(spec, Right, FromStart(Right).Click().Build(), Ms(200)));
    }

    [Fact]
    public void Direction_statistics_count_overshoot_rate()
    {
        static AimTrialEvaluation E(AimDirection d, bool overshoot, double distance) =>
            new(AimTrialOutcome.Hit, d, 0, 300, null, false, null, null, 0, null, overshoot, distance, 1);

        var stats = AimDirectionStatistics.Compute([E(AimDirection.Left, true, 10), E(AimDirection.Left, true, 30), E(AimDirection.Left, false, 0), E(AimDirection.Up, false, 0)]);

        var left = stats.Single(s => s.Direction == AimDirection.Left);
        Assert.Equal(3, left.Trials);
        Assert.Equal(2.0 / 3, left.OvershootRate!.Value, 10);
        Assert.Equal(20, left.MedianOvershootDistance);
        Assert.Null(stats.Single(s => s.Direction == AimDirection.Right).OvershootRate);
    }

    [Fact]
    public void Direction_statistics_from_rows_match_evaluations()
    {
        var over = FromStart(Right).Wait(200).MoveTo(new ScreenPoint(450, 300), TimeSpan.FromMilliseconds(100), 3).MoveTo(new ScreenPoint(400, 300)).Click().Build();
        var clean = FromStart(Right).Wait(200).MoveTo(new ScreenPoint(400, 300), TimeSpan.FromMilliseconds(100), 3).Click().Build();
        var rows = TrialRows.FromAiming([Record(AimTrialEvaluator.Evaluate(Right, over), over), Record(AimTrialEvaluator.Evaluate(Right, clean), clean)]);

        var right = AimDirectionStatistics.FromRows(rows).Single(s => s.Direction == AimDirection.Right);

        Assert.Equal(2, right.Trials);
        Assert.Equal(1, right.Overshoots);
        Assert.Equal(30, right.MedianOvershootDistance);
    }

    [Fact]
    public void Direction_statistics_from_rows_count_undershoot_and_lateral()
    {
        var shortThenCorrect = FromStart(Right).Wait(200).MoveTo(new ScreenPoint(330, 300), TimeSpan.FromMilliseconds(100), 10).Wait(200)
            .MoveTo(new ScreenPoint(400, 300), TimeSpan.FromMilliseconds(300), 10).Click().Build();
        var beside = FromStart(Right).Wait(200).MoveTo(new ScreenPoint(400, 340), TimeSpan.FromMilliseconds(100), 10).Wait(200)
            .MoveTo(new ScreenPoint(400, 300), TimeSpan.FromMilliseconds(300), 10).Click().Build();
        var rows = TrialRows.FromAiming([Record(AimTrialEvaluator.Evaluate(Right, shortThenCorrect), shortThenCorrect), Record(AimTrialEvaluator.Evaluate(Right, beside), beside)]);

        var right = AimDirectionStatistics.FromRows(rows).Single(s => s.Direction == AimDirection.Right);

        Assert.Equal(1, right.Undershoots);
        Assert.Equal(50, right.MedianUndershootDistance);
        Assert.Equal(1, right.LateralMisses);
        Assert.Equal(40, right.MedianLateralDistance);
        Assert.Equal(1, right.RightOfDirection);
        Assert.Equal(0.5, right.UndershootRate);
    }

    private static TrialRecord<AimTrialSpec, AimTrialLayout, AimTrialEvaluation> Record(AimTrialEvaluation e, IReadOnlyList<InputEvent> events) =>
        new(new AimTrialSpec(0, false, 40, 300, 0, TimeSpan.FromMilliseconds(800)), Right, Ms(0), Ms(1000), events, false, e);
}

public class AimBatteryPlannerTests
{
    [Fact]
    public void Same_seed_same_plan_practice_first_and_balanced_directions()
    {
        var options = new AimBatteryOptions();
        var a = AimBatteryPlanner.Create(options, 7);

        Assert.Equal(a, AimBatteryPlanner.Create(options, 7));
        Assert.Equal(options.PracticeTrials + options.Trials, a.Count);
        Assert.All(a.Take(options.PracticeTrials), s => Assert.True(s.IsPractice));
        Assert.All(a, s => Assert.InRange(s.Foreperiod, options.MinForeperiod, options.MaxForeperiod));

        var directions = a.Where(s => !s.IsPractice).GroupBy(s => AimTrialEvaluator.DirectionOf(s.AngleDegrees)).ToDictionary(g => g.Key, g => g.Count());
        Assert.All(Enum.GetValues<AimDirection>(), d => Assert.Equal(10, directions[d]));
    }
}
