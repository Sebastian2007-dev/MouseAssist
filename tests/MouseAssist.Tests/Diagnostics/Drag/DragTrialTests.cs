using MouseAssist.Core.Input;
using MouseAssist.Core.Input.Synthetic;
using MouseAssist.Diagnostics.Drag;
using MouseAssist.Diagnostics.Trials;
using static MouseAssist.Tests.Diagnostics.Clicks.ClickTestData;

namespace MouseAssist.Tests.Diagnostics.Drag;

public class DragTrialTests
{
    /// <summary>Objekt 64×64 bei (100, 100), Mitte (132, 132); Zone 100×100 bei (400, 100), Mitte (450, 150).</summary>
    private static readonly DragTrialLayout Layout = new(new ScreenRect(100, 100, 64, 64), new ScreenRect(400, 100, 100, 100));

    private static InputSequenceBuilder AtObject() => new(Layout.DragObject.Center);

    private static DragTrialEvaluation Evaluate(IReadOnlyList<InputEvent> events) => DragTrialEvaluator.Evaluate(Layout, events, Thresholds);

    [Fact]
    public void Drag_into_zone_is_success_with_metrics()
    {
        var events = AtObject().Down().Wait(150).MoveTo(Layout.DropZone.Center, TimeSpan.FromMilliseconds(500), 10).Wait(50).Up().Build();

        var evaluation = Evaluate(events);

        Assert.Equal(DragTrialOutcome.Success, evaluation.Outcome);
        Assert.Equal(TimeSpan.FromMilliseconds(200), evaluation.StartDelay); // 150 ms Halten + erster Schritt (50 ms) überschreitet Schwelle
        Assert.Equal(TimeSpan.FromMilliseconds(500), evaluation.DragDuration);
        Assert.Equal(0, evaluation.DropDeviation);
        Assert.Equal(0, evaluation.DropDistanceOutsideZone);
    }

    [Fact]
    public void Early_release_outside_zone_is_reported_with_distance()
    {
        var events = AtObject().Drag(new ScreenPoint(380, 150), TimeSpan.FromMilliseconds(400)).Build();

        var evaluation = Evaluate(events);

        Assert.Equal(DragTrialOutcome.DroppedOutsideTarget, evaluation.Outcome);
        Assert.Equal(20, evaluation.DropDistanceOutsideZone);
    }

    [Fact]
    public void Release_before_drag_threshold_is_not_dragged()
    {
        Assert.Equal(DragTrialOutcome.NotDragged, Evaluate(AtObject().ClickWithDrift(3, 0, TimeSpan.FromMilliseconds(100)).Build()).Outcome);
    }

    [Fact]
    public void Press_outside_object_is_miss()
    {
        var events = new InputSequenceBuilder(new ScreenPoint(50, 50)).Drag(Layout.DropZone.Center, TimeSpan.FromMilliseconds(300)).Build();

        Assert.Equal(DragTrialOutcome.MissedObject, Evaluate(events).Outcome);
    }

    [Fact]
    public void Right_button_drag_is_wrong_button()
    {
        var events = AtObject().Drag(Layout.DropZone.Center, TimeSpan.FromMilliseconds(300), button: MouseButton.Right).Build();

        Assert.Equal(DragTrialOutcome.WrongButton, Evaluate(events).Outcome);
    }

    [Fact]
    public void Unreleased_drag_is_reported()
    {
        var events = AtObject().Down().MoveTo(Layout.DropZone.Center, TimeSpan.FromMilliseconds(300), 5).Build();

        Assert.Equal(DragTrialOutcome.PressNotReleased, Evaluate(events).Outcome);
    }

    [Fact]
    public void Protocol_completes_after_first_release_and_settle()
    {
        var protocol = new DragTrialProtocol(Thresholds, TimeSpan.FromMilliseconds(500));
        var spec = new DragTrialSpec(0, false, 64, 100, 300, 0);
        var events = AtObject().Drag(Layout.DropZone.Center, TimeSpan.FromMilliseconds(300)).Build(); // Up bei 300 ms

        Assert.False(protocol.IsComplete(spec, Layout, events, Ms(799)));
        Assert.True(protocol.IsComplete(spec, Layout, events, Ms(800)));
    }

    [Fact]
    public void Planner_balances_combinations_and_is_reproducible()
    {
        var plan = DragBatteryPlanner.Create(new DragBatteryOptions(), seed: 5);

        Assert.Equal(23, plan.Count);
        Assert.All(plan.Take(3), s => Assert.True(s.IsPractice));
        var counts = plan.Where(s => !s.IsPractice).GroupBy(s => (s.ZoneSize, s.Distance)).Select(g => g.Count()).ToArray();
        Assert.Equal(4, counts.Length);
        Assert.All(counts, c => Assert.Equal(5, c));
        Assert.Equal(plan, DragBatteryPlanner.Create(new DragBatteryOptions(), seed: 5));
    }

    [Fact]
    public void Summary_groups_all_drag_trials()
    {
        var spec = new DragTrialSpec(0, false, 64, 100, 300, 0);
        var ok = DragTrialEvaluator.Evaluate(Layout, AtObject().Drag(Layout.DropZone.Center, TimeSpan.FromMilliseconds(300)).Build(), Thresholds);
        var records = new[]
        {
            new TrialRecord<DragTrialSpec, DragTrialLayout, DragTrialEvaluation>(spec, Layout, Ms(0), Ms(1), [], false, ok),
        };

        var summary = Assert.Single(DragBatterySummary.Create(records));

        Assert.Equal(1, summary.Successes);
    }
}
