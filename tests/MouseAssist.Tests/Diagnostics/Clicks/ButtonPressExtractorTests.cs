using MouseAssist.Core.Input;
using MouseAssist.Diagnostics.Clicks;
using static MouseAssist.Tests.Diagnostics.Clicks.ClickTestData;

namespace MouseAssist.Tests.Diagnostics.Clicks;

public class ButtonPressExtractorTests
{
    [Fact]
    public void Click_without_movement_has_zero_drift()
    {
        var press = Assert.Single(ButtonPressExtractor.Extract(AtTarget().Click().Build(), Thresholds));

        Assert.Equal(0, press.MaxDrift);
        Assert.False(press.ExceededDragArea);
        Assert.Equal(TimeSpan.FromMilliseconds(80), press.HoldDuration);
    }

    [Fact]
    public void Drift_is_maximum_not_end_distance()
    {
        // Ausschlag 6 px nach rechts und zurück zur Startposition: Enddistanz 0, maximale Drift 6
        var events = AtTarget().Down().Wait(20).MoveBy(6, 0).Wait(20).MoveBy(-6, 0).Wait(20).Up().Build();

        var press = Assert.Single(ButtonPressExtractor.Extract(events, Thresholds));

        Assert.Equal(6, press.MaxDrift);
        Assert.True(press.ExceededDragArea);
        Assert.Equal(press.DownPosition, press.UpPosition);
    }

    [Fact]
    public void Movement_before_down_is_not_drift()
    {
        var events = At(0, 0).MoveTo(Target.Center, TimeSpan.FromMilliseconds(200), 5).Click().Build();

        Assert.Equal(0, Assert.Single(ButtonPressExtractor.Extract(events, Thresholds)).MaxDrift);
    }

    [Fact]
    public void Unreleased_press_is_reported()
    {
        var press = Assert.Single(ButtonPressExtractor.Extract(AtTarget().Down().Build(), Thresholds));

        Assert.False(press.IsReleased);
        Assert.Null(press.HoldDuration);
    }

    [Fact]
    public void Overlapping_buttons_are_separate_presses_in_down_order()
    {
        var events = AtTarget().Down(MouseButton.Left).Wait(10).Down(MouseButton.Right).Wait(10).Up(MouseButton.Left).Wait(10).Up(MouseButton.Right).Build();

        var presses = ButtonPressExtractor.Extract(events, Thresholds);

        Assert.Equal([MouseButton.Left, MouseButton.Right], presses.Select(p => p.Button));
        Assert.All(presses, p => Assert.True(p.IsReleased));
    }

    [Fact]
    public void Orphan_up_is_ignored()
    {
        var orphanUp = InputEvent.ButtonUp(Ms(0), Target.Center, MouseButton.Left, PressedButtons.None);

        Assert.Empty(ButtonPressExtractor.Extract([orphanUp], Thresholds));
    }
}
